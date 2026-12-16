using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Sites.Api;

namespace Sites.Server;

/// <summary>The administrator's sign-in: one password (Admin:PasswordHash), a cookie for the session.</summary>
public static class AuthEndpoints
{
    public const string AdminRole = "admin";

    /// <summary>The rate limit on signing in (<see cref="SiteSetup.AddSite"/>).</summary>
    internal const string LoginLimit = "login";

    /// <summary>The claim holding <see cref="AdminPassword.Stamp"/> of the password the session began with.</summary>
    private static string PasswordStampClaim(Site site) => $"{site.Name}:wachtwoord";

    /// <summary>Refuses a session cookie made before the password changed (or with no stamp at all).</summary>
    internal static async Task RejectOldPasswordSessions(CookieValidatePrincipalContext context)
    {
        IServiceProvider services = context.HttpContext.RequestServices;
        string? current = services.GetRequiredService<IConfiguration>()["Admin:PasswordHash"];
        string claim = PasswordStampClaim(services.GetRequiredService<Site>());
        if (!AdminPassword.IsConfigured(current) || context.Principal?.FindFirst(claim)?.Value != AdminPassword.Stamp(current))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(SharedRoutes.Auth.Session, (HttpContext context, IConfiguration configuration) =>
            Results.Ok(new SessionDto(
                context.User.IsInRole(AdminRole),
                AdminPassword.IsConfigured(configuration["Admin:PasswordHash"]))));

        app.MapPost(SharedRoutes.Auth.Login, async (LoginInput input, HttpContext context, IConfiguration configuration, Site site, ILoggerFactory loggers) =>
        {
            ILogger logger = loggers.CreateLogger(typeof(AuthEndpoints));
            string? hash = configuration["Admin:PasswordHash"];
            if (!AdminPassword.IsConfigured(hash))
            {
                return Results.Json(new ProblemDto("Beheer is op deze server niet ingesteld."), statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            if (!AdminPassword.Verify(input.Password ?? "", hash))
            {
                logger.LogWarning("Failed administrator sign-in from {Address}", context.Connection.RemoteIpAddress);
                return Results.Json(new ProblemDto("Dat wachtwoord klopt niet."), statusCode: StatusCodes.Status401Unauthorized);
            }

            logger.LogInformation("Administrator signed in from {Address}", context.Connection.RemoteIpAddress);
            ClaimsIdentity identity = new([
                    new Claim(ClaimTypes.Name, "beheerder"),
                    new Claim(ClaimTypes.Role, AdminRole),
                    new Claim(PasswordStampClaim(site), AdminPassword.Stamp(hash)),
                ],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });
            return Results.Ok(new SessionDto(true, true));
        }).WithMetadata(new RequestSizeLimitAttribute(4 * 1024)).RequireRateLimiting(LoginLimit);

        app.MapPost(SharedRoutes.Auth.Logout, async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok(new SessionDto(false, true));
        });
    }
}
