using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Sites.Server;

/// <summary>Sets a site's server up: the data folder, photos, the administrator's sign-in and the browser's defences.</summary>
public static class SiteSetup
{
    /// <summary>The services every site has. Returns the data folder (Data:Path): on the VPS a volume at /data,
    /// so the database, the photos and the cookie keys survive a new image.</summary>
    public static string AddSite(this WebApplicationBuilder builder, Site site)
    {
        // The development password is public (README, appsettings.Development.json): refuse to run with it
        // anywhere else, rather than serve a site anyone can change.
        if (!builder.Environment.IsDevelopment() && AdminPassword.Verify(site.DevelopmentPassword, builder.Configuration["Admin:PasswordHash"]))
        {
            throw new InvalidOperationException(
                $"Admin:PasswordHash is the hash of the development password, in the {builder.Environment.EnvironmentName} environment. Make a new one with hash-password.");
        }

        // No "Server: Kestrel": nothing for a visitor to look up vulnerabilities by.
        builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

        string dataPath = Path.GetFullPath(builder.Configuration["Data:Path"] ?? "/data", builder.Environment.ContentRootPath);
        Directory.CreateDirectory(dataPath);

        builder.Services.AddSingleton(site);
        builder.Services.AddSingleton(new PhotoStore(Path.Combine(dataPath, "photos")));
        builder.Services.AddDataProtection()
            .SetApplicationName(site.Name)
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataPath, "keys")));

        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            // __Host-: only ever set by this host itself, over HTTPS, for the whole site; a sibling such as
            // vault.jipwijnia.nl cannot plant one for .jipwijnia.nl. Plain HTTP in Development cannot hold it.
            options.Cookie.Name = builder.Environment.IsDevelopment() ? $"{site.Name}.beheer" : $"__Host-{site.Name}.beheer";
            options.Cookie.HttpOnly = true;
            // Strict, and every change is a JSON request: another site cannot make a signed-in browser change anything.
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            // A new password signs out every session made with the old one.
            options.Events.OnValidatePrincipal = AuthEndpoints.RejectOldPasswordSessions;
            // An API answers 401 and 403; there is no sign-in page to redirect to.
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
        });
        builder.Services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireRole(AuthEndpoints.AdminRole).Build());

        // Guessing the password: ten tries a minute per address (per /64 network for IPv6). Behind Traefik the
        // address comes from X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED=true, as compose.yaml sets).
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthEndpoints.LoginLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientAddress.PartitionKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
        });

        return dataPath;
    }

    /// <summary>A copy of the site's database every day, in the data folder's backups/.</summary>
    public static IServiceCollection AddDatabaseBackup<TDb>(this IServiceCollection services, string dataPath) where TDb : DbContext =>
        services.AddHostedService(provider => new DatabaseBackup<TDb>(
            provider.GetRequiredService<IServiceScopeFactory>(), provider.GetRequiredService<Site>(), Path.Combine(dataPath, "backups"),
            provider.GetRequiredService<ILogger<DatabaseBackup<TDb>>>()));

    /// <summary>The middleware every site has, in order: headers, the sign-in, then the files of the Blazor app.</summary>
    public static void UseSite(this WebApplication app)
    {
        if (!AdminPassword.IsConfigured(app.Configuration["Admin:PasswordHash"]))
        {
            app.Logger.LogWarning("Admin:PasswordHash is not set: nobody can sign in to change anything.");
        }

        app.UseSecurityHeaders(app.Services.GetRequiredService<Site>().ContentSecurityPolicy, reportOnly: app.Environment.IsDevelopment());
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.UseBlazorFrameworkFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                // index.html, the service worker and every script and style (blazor.webassembly.js and dotnet.js
                // included: no hash in their names) are checked on every visit (cheap 304s); the other framework
                // files carry a hash in their name and are cached by the browser.
                string name = context.File.Name;
                if (app.Environment.IsDevelopment() || name.EndsWith(".html") || name.EndsWith(".css") || name.EndsWith(".js"))
                {
                    context.Context.Response.Headers.CacheControl = "no-cache";
                }
            },
        });
    }
}
