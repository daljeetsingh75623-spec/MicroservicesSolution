using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace InventoryService.Services;

public static class AuthSchemes
{
    public const string InternalApiKey = "InternalApiKey";
    public const string MultiAuth = "MultiAuth";
}

public static class AppPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string AdminOrInternal = "AdminOrInternal";
}

public class InternalApiKeyOptions : AuthenticationSchemeOptions { }

/// <summary>
/// Authenticates trusted service-to-service calls via the "X-Internal-Api-Key" header.
/// Used by OrderService to call reduce_stock / restore_stock without impersonating a user.
/// </summary>
public class InternalApiKeyHandler : AuthenticationHandler<InternalApiKeyOptions>
{
    private const string HeaderName = "X-Internal-Api-Key";
    private readonly IConfiguration _config;

    public InternalApiKeyHandler(
        IOptionsMonitor<InternalApiKeyOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration config)
        : base(options, logger, encoder)
    {
        _config = config;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var providedKey))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var expectedKey = _config["Internal:ApiKey"];
        if (string.IsNullOrEmpty(expectedKey) || providedKey != expectedKey)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid internal API key."));
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "internal-service"),
            new Claim("internal_service", "true")
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
