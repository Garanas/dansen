using System.Security.Claims;
using DanceVisualiser.Choreography.Api;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace DanceVisualiser.Server.Api;

/// <summary>The administrator's sign-in: one password (Admin:PasswordHash), a cookie for the session.</summary>
internal static class AuthEndpoints
{
    public const string AdminRole = "admin";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Auth.Session, (HttpContext context, IConfiguration configuration) =>
            Results.Ok(new SessionDto(
                context.User.IsInRole(AdminRole),
                AdminPassword.IsConfigured(configuration["Admin:PasswordHash"]))));

        app.MapPost(ApiRoutes.Auth.Login, async (LoginInput input, HttpContext context, IConfiguration configuration, ILogger<Program> logger) =>
        {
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

            ClaimsIdentity identity = new([new Claim(ClaimTypes.Name, "beheerder"), new Claim(ClaimTypes.Role, AdminRole)],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });
            return Results.Ok(new SessionDto(true, true));
        }).WithMetadata(new RequestSizeLimitAttribute(4 * 1024)).RequireRateLimiting("login");

        app.MapPost(ApiRoutes.Auth.Logout, async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok(new SessionDto(false, true));
        });
    }
}
