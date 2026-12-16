using System.Security.Cryptography;
using System.Text.Json;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Choreography.Yaml;
using DanceVisualiser.Server;
using DanceVisualiser.Server.Api;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

if (args is ["hash-password", ..])
{
    return AdminPassword.RunCommand();
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// The data folder, the photos, the administrator's sign-in and the security headers: the same on every site.
string dataPath = builder.AddSite(DansenSite.Site);

// The figures, dances and routines from content/: read and checked once. A broken figure stops the
// server here, with every problem listed, rather than showing up in the app.
string contentPath = ServerPaths.Content(builder.Configuration["Content:Path"] ?? "content", builder.Environment.ContentRootPath);
Catalog catalog = ContentLoader.Load(contentPath);
byte[] catalogJson = JsonSerializer.SerializeToUtf8Bytes(CatalogDto.From(catalog), ApiJson.Default.CatalogDto);
string catalogTag = $"\"{Convert.ToHexString(SHA256.HashData(catalogJson))[..16]}\"";
builder.Services.AddSingleton(catalog);

// Lessons, tips and the diary (SQLite), with a copy every day.
builder.Services.AddDbContext<DanceDb>(options => options.UseSqlite($"Data Source={Path.Combine(dataPath, "dansen.db")}", sqlite => sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
builder.Services.AddDatabaseBackup<DanceDb>(dataPath);

// Title and picture of a pasted YouTube or Spotify link (oEmbed); a generic name, no contact details.
builder.Services.AddHttpClient<MusicLookup>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(8);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("dansen/1.0");
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApiJson.Default);
    // As ApiJson itself: a null where the type allows none is a 400, not a NullReferenceException.
    options.SerializerOptions.RespectNullableAnnotations = true;
});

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

app.UseSite();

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
app.MapPhotoEndpoints();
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
