# Auth, Inventory & Order Microservices

Three independent ASP.NET Core 8 Web APIs, each owning its own PostgreSQL database
(`auth_db`, `inventory_db`, `order_db`), implementing the spec in the machine test:
JWT authentication with roles, product/stock management, and a transactional order flow.

## Architecture

```
                    ┌──────────────┐
   client  ───────► │ Auth Service │  issues JWTs, owns users/auth_db
                    └──────────────┘
                            │ (shared JWT signing key — no gateway needed;
                            │  every service validates tokens independently)
                            ▼
   client ─JWT─► ┌────────────────────┐        ┌──────────────────────┐
                 │ Inventory Service  │ ◄────► │   Order Service       │
                 │ owns products/     │  HTTP  │   owns orders/        │
                 │ inventory_db       │ (X-Internal-Api-Key) order_db  │
                 └────────────────────┘        └──────────────────────┘
```

- **Auth Service** issues JWTs containing `sub` (user id), `role` (`ADMIN`/`USER`), and
  standard claims. All three services validate tokens with the **same shared signing key**
  (`Jwt:Key`), so Inventory and Order can authorize requests without calling back to Auth.
- **Inventory Service** owns `products` and enforces "only Admin can add/update stock/products".
- **Order Service** owns `orders` / `order_items`. It has **no direct access to
  `inventory_db`** — it talks to Inventory Service over HTTP, authenticated with a shared
  **internal API key** (`X-Internal-Api-Key` header), so it can reserve/restore stock without
  impersonating a user.

### How "transactional" order placement works across two databases

A single order spans two services' databases, so a normal SQL transaction can't cover both.
`OrderOrchestrationService` implements an orchestration-style saga:

1. **Validate** every line item (product exists, is active, has enough stock) by calling
   Inventory Service.
2. **Reduce stock** item by item via `POST /api/products/{id}/reduce_stock`. If any reduction
   fails, everything already reduced is **compensated** (restored) via
   `POST /api/products/{id}/restore_stock`, and the whole order is rejected — nothing is
   persisted.
3. Only once every item's stock has been successfully reserved is the `Order` +
   `OrderItem` rows written, with status `CONFIRMED`.
4. **Cancellation** (`PATCH /api/orders/{id}/cancel`) restores stock for every item and flips
   the status to `CANCELLED`.

This gives the "check stock → deduct stock → create order → mark CONFIRMED, reject entirely
on any failure" behavior the spec asks for, without a distributed transaction.

## Cross-cutting concerns

- **JWT validation** — `AddJwtBearer` in each service, shared signing key/issuer/audience.
- **RBAC** — `[Authorize(Roles = "ADMIN")]` on admin-only endpoints (product create/update/
  delete, direct stock changes); Order/Inventory read endpoints just require `[Authorize]`.
- **Global exception handling** — `Middleware/ExceptionMiddleware.cs` in every service maps
  domain exceptions (`NotFoundAppException`, `ValidationAppException`, `ForbiddenAppException`,
  `ConflictException`, `InsufficientStockException`) to the right HTTP status + a consistent
  JSON error body, and logs unhandled exceptions.
- **Logging** — structured `ILogger` calls on registration/login, stock changes, order
  creation/cancellation, and saga compensation (including a distinct `COMPENSATION FAILED`
  error log if a restore call itself fails, since that needs manual reconciliation).

## Running it

```bash
docker compose up --build
```

This starts three Postgres instances (ports `5433`/`5434`/`5435`) seeded from `sql/*.sql`,
and the three services:

| Service   | URL                     | Swagger              |
|-----------|-------------------------|-----------------------|
| Auth      | http://localhost:5001   | /swagger              |
| Inventory | http://localhost:5002   | /swagger              |
| Order     | http://localhost:5003   | /swagger              |

Each service also calls `Database.EnsureCreated()` on startup as a dev convenience, so you
don't need `dotnet ef migrations` to get going — the `sql/*.sql` init scripts (matching the
schema given in the spec, including the check constraints) are the source of truth for schema.

### Running without Docker

Each project is a normal ASP.NET Core Web API:

```bash
cd AuthService && dotnet restore && dotnet run
cd InventoryService && dotnet restore && dotnet run
cd OrderService && dotnet restore && dotnet run
```

Point each `appsettings.json` connection string at your local Postgres, and set
`Services:InventoryServiceBaseUrl` in OrderService to wherever Inventory is actually running.

## Example walkthrough (curl)

```bash
# 1. Register an admin (Role defaults to USER unless you pass "ADMIN")
curl -s -X POST http://localhost:5001/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"admin1","password":"Passw0rd!","role":"ADMIN"}' | jq

# 2. Log in as admin, grab the token
TOKEN=$(curl -s -X POST http://localhost:5001/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin1","password":"Passw0rd!"}' | jq -r .token)

# 3. Create a product (admin only)
PRODUCT_ID=$(curl -s -X POST http://localhost:5002/api/products \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"productName":"Wireless Mouse","stockQty":50,"isActive":true}' | jq -r .productId)

# 4. Register + log in as a regular user
curl -s -X POST http://localhost:5001/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"buyer1","password":"Passw0rd!"}' | jq

USER_TOKEN=$(curl -s -X POST http://localhost:5001/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"buyer1","password":"Passw0rd!"}' | jq -r .token)

# 5. Place an order
curl -s -X POST http://localhost:5003/api/orders \
  -H "Authorization: Bearer $USER_TOKEN" -H "Content-Type: application/json" \
  -d "{\"items\":[{\"productId\":\"$PRODUCT_ID\",\"quantity\":2}]}" | jq

# 6. View my orders / cancel one
curl -s http://localhost:5003/api/orders/my-orders -H "Authorization: Bearer $USER_TOKEN" | jq
```

## Notable design decisions / assumptions

- **Role assignment on register**: the spec doesn't describe a separate admin-provisioning
  flow, so `POST /api/auth/register` accepts an optional `role` field (defaults to `USER`).
  In a real system this would be locked down (invite-only admin creation); it's left open here
  to make the assignment easy to exercise end-to-end.
- **`reduce_stock` / `restore_stock`** are reachable either by an `ADMIN` JWT or the internal
  API key, since Order Service needs to call them as part of the saga without acting as a
  specific user.
- **DB-per-service** is implemented literally (three separate Postgres containers/databases)
  per the spec's database script, rather than one shared instance.
- Duplicate `productId` entries in a single order request are merged (quantities summed)
  before validation, so the same product isn't checked/reduced twice.
