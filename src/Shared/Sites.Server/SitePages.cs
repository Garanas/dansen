using System.Globalization;
using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace Sites.Server;

/// <summary>The pages of a site's app as the server sends them, and what it tells search engines about them.</summary>
public static class SitePages
{
    private const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>Every path nothing else answers is a page of the app: index.html with the head of that page. One
    /// that does not exist is a 404 with the same app.</summary>
    public static void MapPages(this WebApplication app, Func<HttpContext, string, CancellationToken, Task<PageHead>> headOf)
    {
        string? indexHtml = null;
        app.MapFallback(async (HttpContext context, Site site, CancellationToken ct) =>
        {
            if (indexHtml is null || app.Environment.IsDevelopment())
            {
                IFileInfo file = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
                if (!file.Exists)
                {
                    return Results.NotFound();
                }

                using StreamReader reader = new(file.CreateReadStream());
                indexHtml = await reader.ReadToEndAsync(ct);
            }

            string path = context.Request.Path.Value ?? "/";
            PageHead head = await headOf(context, path, ct);
            context.Response.Headers.CacheControl = "no-cache";
            context.Response.StatusCode = head.Found ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
            return Results.Content(head.Apply(indexHtml, site.Title, Address(context), path), "text/html; charset=utf-8", Encoding.UTF8, context.Response.StatusCode);
        });
    }

    /// <summary>The parts of a path, unescaped: "/recepten/hummus" → ["recepten", "hummus"].</summary>
    public static string[] Parts(string path) =>
        [.. path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString)];

    /// <summary>The address of the site with a slash at the end. Behind the proxy the scheme and host come from
    /// X-Forwarded-*.</summary>
    public static string Address(HttpContext context) => $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/";

    /// <summary>robots.txt: everything but the API (the photos excepted) and the pages in <paramref name="closed"/>.</summary>
    public static IResult Robots(HttpContext context, string sitemap, params string[] closed)
    {
        context.Response.Headers.CacheControl = "public, max-age=3600";
        StringBuilder text = new("User-agent: *\nAllow: /api/photos/\nDisallow: /api/\n");
        foreach (string path in closed)
        {
            text.Append($"Disallow: {path}\n");
        }

        text.Append($"\nSitemap: {Address(context)}{sitemap.TrimStart('/')}\n");
        return Results.Text(text.ToString(), "text/plain; charset=utf-8");
    }

    /// <summary>The sitemap of these pages; paths without a leading slash, already escaped.</summary>
    public static IResult Sitemap(HttpContext context, IEnumerable<(string Path, DateOnly? Modified)> pages)
    {
        string site = Address(context);
        StringBuilder text = new();
        using (XmlWriter xml = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
        {
            xml.WriteStartElement("urlset", SitemapNamespace);
            foreach ((string path, DateOnly? modified) in pages)
            {
                xml.WriteStartElement("url", SitemapNamespace);
                xml.WriteElementString("loc", SitemapNamespace, site + path);
                if (modified is DateOnly date)
                {
                    xml.WriteElementString("lastmod", SitemapNamespace, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }

                xml.WriteEndElement();
            }

            xml.WriteEndElement();
        }

        context.Response.Headers.CacheControl = "public, max-age=3600";
        return Results.Text("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + text, "application/xml; charset=utf-8", Encoding.UTF8);
    }
}
