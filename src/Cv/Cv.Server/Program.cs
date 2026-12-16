using Cv.Server.Blog;
using Cv.Server.Components;
using Cv.Server.Content;
using Cv.Server.Tools;
using Microsoft.AspNetCore.DataProtection;
using Sites.Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// No "Server: Kestrel", as on the other sites.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// The cv: read and checked once. A mistake in the file stops the server here, with every problem listed.
string contentFile = Path.Combine(AppContext.BaseDirectory, "Content", "cv.yaml");
builder.Services.AddSingleton(Resume.Load(File.ReadAllText(contentFile), builder.Configuration.GetValue<bool>("Content:ShowDrafts")));

// The blog: Markdown in Content/blog, read and checked once, like the cv. The code it shows from GitHub is fetched
// after the start (SnippetFetcher); until then a post links to it.
string blogFolder = builder.Configuration["Content:Blog"] ?? Path.Combine(AppContext.BaseDirectory, "Content", "blog");
Snippets snippets = new();
builder.Services.AddSingleton(snippets);
builder.Services.AddSingleton(Posts.Load(blogFolder, builder.Configuration.GetValue<bool>("Content:ShowDrafts"), snippets));
builder.Services.AddHttpClient(SnippetFetcher.Client, client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("jipwijnia.nl");
});
builder.Services.AddHostedService<SnippetFetcher>();

// Pages are rendered here and sent complete; the browser gets no Blazor. A form that posts to the server
// works with this as it is, apart from the keys below.
builder.Services.AddRazorComponents();

// The keys of antiforgery tokens live in memory: there is no volume, and no form yet. Once there is one, keep
// them (PersistKeysToFileSystem on a volume), or a form opened before a deploy is refused after it.
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

WebApplication app = builder.Build();

// The browser may load nothing from another host, and runs only our own script files.
app.UseSecurityHeaders(SecurityHeaders.Policy(), reportOnly: app.Environment.IsDevelopment());
app.UseStatusCodePagesWithReExecute("/niet-gevonden", createScopeForStatusCodePages: true);

// Razor components answer GET only, while link checkers ask with HEAD. Kestrel still leaves the body out.
app.Use((context, next) =>
{
    if (HttpMethods.IsHead(context.Request.Method))
    {
        context.Request.Method = HttpMethods.Get;
    }

    return next();
});
app.UseRouting();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>();
app.MapGet("/healthz", () => Results.Text("ok"));
app.MapGet("/robots.txt", (HttpContext context) => SitePages.Robots(context, "sitemap.xml"));
app.MapGet("/sitemap.xml", (HttpContext context, Posts posts) => SitePages.Sitemap(context,
    [
        ("", null),
        ("gereedschap", null),
        .. ToolCatalog.All.Select(tool => ($"gereedschap/{tool.Slug}", (DateOnly?)null)),
        ("blog", posts.All.Select(post => (DateOnly?)(post.Updated ?? post.Date)).FirstOrDefault()),
        .. posts.All.Select(post => (post.Path, post.Updated ?? post.Date)),
    ]));

app.Run();

/// <summary>Exposed for the tests (WebApplicationFactory).</summary>
public partial class Program;
