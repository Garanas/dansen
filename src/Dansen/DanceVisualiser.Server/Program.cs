using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.RateLimiting;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Choreography.Yaml;
using DanceVisualiser.Server;
using DanceVisualiser.Server.Api;
using DanceVisualiser.Server.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

if (args is ["hash-password", ..])
{
    return AdminPassword.RunCommand();
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// No "Server: Kestrel": nothing for a visitor to look up vulnerabilities by.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// The figures, dances and routines from content/: read and checked once. A broken figure stops the
// server here, with every problem listed, rather than showing up in the app.
string contentPath = ServerPaths.Content(builder.Configuration["Content:Path"] ?? "content", builder.Environment.ContentRootPath);
Catalog catalog = ContentLoader.Load(contentPath);
byte[] catalogJson = JsonSerializer.SerializeToUtf8Bytes(CatalogDto.From(catalog), ApiJson.Default.CatalogDto);
string catalogTag = $"\"{Convert.ToHexString(SHA256.HashData(catalogJson))[..16]}\"";
builder.Services.AddSingleton(catalog);

// Lessons, tips and the diary (SQLite), the diary's photos and the keys that protect the sign-in cookie, both in the data folder: on the
// VPS a volume at /data, so they survive a new image.
string dataPath = Path.GetFullPath(builder.Configuration["Data:Path"] ?? "/data", builder.Environment.ContentRootPath);
Directory.CreateDirectory(dataPath);
builder.Services.AddDbContext<DanceDb>(options => options.UseSqlite($"Data Source={Path.Combine(dataPath, "dansen.db")}", sqlite => sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
builder.Services.AddSingleton(new PhotoStore(Path.Combine(dataPath, "photos")));
builder.Services.AddHostedService(services => new DatabaseBackup(
    services.GetRequiredService<IServiceScopeFactory>(), Path.Combine(dataPath, "backups"), services.GetRequiredService<ILogger<DatabaseBackup>>()));

// Title and picture of a pasted YouTube or Spotify link (oEmbed); a generic name, no contact details.
builder.Services.AddHttpClient<MusicLookup>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(8);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("dansen/1.0");
});
builder.Services.AddDataProtection()
    .SetApplicationName("dansen")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataPath, "keys")));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApiJson.Default);
    // As ApiJson itself: a null where the type allows none is a 400, not a NullReferenceException.
    options.SerializerOptions.RespectNullableAnnotations = true;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    // __Host-: only ever set by this host itself, over HTTPS, for the whole site; a sibling such as
    // vault.jipwijnia.nl cannot plant one for .jipwijnia.nl. Plain HTTP in Development cannot hold it.
    options.Cookie.Name = builder.Environment.IsDevelopment() ? "dansen.beheer" : "__Host-dansen.beheer";
    options.Cookie.HttpOnly = true;
    // Strict, and every change is a JSON request: another site cannot make a signed-in browser change lessons.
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
    .SetDefaultPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireRole(AuthEndpoints.AdminRole).Build());

// Guessing the password: ten tries a minute per address (per /64 network for IPv6). Behind Traefik the
// address comes from X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED=true, as compose.yaml sets).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress.PartitionKey(context.Connection.RemoteIpAddress),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// The development password is public (README, appsettings.Development.json): refuse to run with it
// anywhere else, rather than serve a site anyone can change.
if (!builder.Environment.IsDevelopment() && AdminPassword.Verify(AdminPassword.DevelopmentPassword, builder.Configuration["Admin:PasswordHash"]))
{
    throw new InvalidOperationException(
        $"Admin:PasswordHash is the hash of the development password, in the {builder.Environment.EnvironmentName} environment. Make a new one with hash-password.");
}

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    DanceDb db = scope.ServiceProvider.GetRequiredService<DanceDb>();
    db.Database.Migrate();
    if (app.Configuration.GetValue<bool>("Data:SampleLessons"))
    {
        SampleLessons.AddTo(db);
    }
}

if (!AdminPassword.IsConfigured(app.Configuration["Admin:PasswordHash"]))
{
    app.Logger.LogWarning("Admin:PasswordHash is not set: nobody can sign in to change lessons and tips.");
}

app.UseSecurityHeaders(reportOnly: app.Environment.IsDevelopment());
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

app.MapGet(ApiRoutes.Catalog.Base, (HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers.ETag = catalogTag;
    if (context.Request.Headers.IfNoneMatch == catalogTag)
    {
        return Results.StatusCode(StatusCodes.Status304NotModified);
    }

    return Results.Bytes(catalogJson, "application/json");
});

app.MapAuthEndpoints();
app.MapLessonEndpoints();
app.MapDiaryEndpoints();
app.MapMusicEndpoints();
app.MapTipEndpoints();
app.MapFeedEndpoints();
app.MapSearchEndpoints();
app.MapGet(ApiRoutes.Health, () => Results.Text("ok"));

// Unknown API paths are a 404; every other path is a page of the app: index.html with that page's title,
// description and share picture in its head (Pages/PageHead.cs), so a crawler or a link preview sees what
// the page is about. A figure, lesson or moment that does not exist is a 404 with the same app.
app.Map(ApiRoutes.Unknown, () => Results.NotFound());
string? indexHtml = null;
app.MapFallback(async (HttpContext context, DanceDb db, Catalog pages, CancellationToken ct) =>
{
    if (indexHtml is null || app.Environment.IsDevelopment())
    {
        Microsoft.Extensions.FileProviders.IFileInfo file = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
        if (!file.Exists)
        {
            return Results.NotFound();
        }

        using StreamReader reader = new(file.CreateReadStream());
        indexHtml = await reader.ReadToEndAsync(ct);
    }

    string site = $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/";
    string path = context.Request.Path.Value ?? "/";
    DanceVisualiser.Server.Pages.PageHead head = await DanceVisualiser.Server.Pages.PageHead.ForAsync(path, db, pages, context.SeesDrafts(), ct);
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.StatusCode = head.Found ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
    return Results.Content(head.Apply(indexHtml, site, path), "text/html; charset=utf-8", System.Text.Encoding.UTF8, context.Response.StatusCode);
});

app.Run();
return 0;

/// <summary>Exposed for the integration tests (WebApplicationFactory).</summary>
public partial class Program;

internal static class ServerPaths
{
    /// <summary>The content folder: next to the app when published (/app/content in the image), else the
    /// content/ beside the project (src/Dansen/content) found by walking up, for `dotnet run` and the tests.</summary>
    public static string Content(string configured, string contentRoot)
    {
        string direct = Path.GetFullPath(configured, contentRoot);
        if (Directory.Exists(direct) || Path.IsPathRooted(configured))
        {
            return direct;
        }

        for (DirectoryInfo? dir = new(contentRoot); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, configured);
            if (File.Exists(Path.Combine(candidate, "dances.yaml")))
            {
                return candidate;
            }
        }

        return direct;
    }
}
