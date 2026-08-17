using AuthService.Data;
using AuthService.DTOs;
using AuthService.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Services;

public class UserAuthService : IUserAuthService
{
    private readonly AuthDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly ILogger<UserAuthService> _logger;

    public UserAuthService(AuthDbContext db, ITokenService tokenService, ILogger<UserAuthService> logger)
    {
        _db = db;
        _tokenService = tokenService;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var normalizedUsername = request.Username.Trim();

        var exists = await _db.Users.AnyAsync(u => u.Username == normalizedUsername);
        if (exists)
        {
            throw new ConflictException($"Username '{normalizedUsername}' is already taken.");
        }

        var role = (request.Role?.Trim().ToUpperInvariant()) switch
        {
            Roles.Admin => Roles.Admin,
            _ => Roles.User
        };

        var user = new User
        {
            Username = normalizedUsername,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        _logger.LogInformation("New user registered: {Username} with role {Role}", user.Username, user.Role);

        var (token, expiresAt) = _tokenService.GenerateToken(user);
        return new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = ToResponse(user)
        };
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Username == request.Username.Trim());

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for username {Username}", request.Username);
            throw new UnauthorizedAppException("Invalid username or password.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedAppException("This account has been deactivated.");
        }

        var (token, expiresAt) = _tokenService.GenerateToken(user);
        _logger.LogInformation("User {Username} logged in", user.Username);

        return new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = ToResponse(user)
        };
    }

    public async Task<UserResponse> GetCurrentUserAsync(Guid userId)
    {
        var user = await _db.Users.FindAsync(userId)
            ?? throw new NotFoundAppException("User not found.");

        return ToResponse(user);
    }

    private static UserResponse ToResponse(User user) => new()
    {
        UserId = user.UserId,
        Username = user.Username,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
