using System.Globalization;
using System.Text;
using System.Xml;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Api;

/// <summary>For search engines: <see cref="ApiRoutes.Sitemap"/> lists every page worth finding (the sections,
/// every style and figure, every lesson and moment), <see cref="ApiRoutes.Robots"/> keeps them out of Beheer,
/// the editor and the API, the photos excepted.</summary>
internal static class SearchEndpoints
{
    private const string Namespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>The pages of the app that are the same for everyone, as PageHead knows them.</summary>
    private static readonly string[] Sections = ["", "dagboek", "stijlen", "plekken", "muziek", "tips", "oefenen", "uitleg"];

    public static void MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Robots, (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "public, max-age=3600";
            string text = $"""
                User-agent: *
                Allow: /api/photos/
                Disallow: /api/
                Disallow: /beheer
                Disallow: /editor

                Sitemap: {Site(context)}{ApiRoutes.Sitemap.TrimStart('/')}

                """;
            return Results.Text(text, "text/plain; charset=utf-8");
        });

        app.MapGet(ApiRoutes.Sitemap, async (HttpContext context, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            string site = Site(context);
            List<Moment> moments = await db.Moments.AsNoTracking().Where(m => !m.Draft).ToListAsync(ct);
            List<Lesson> lessons = await db.Lessons.AsNoTracking().Include(l => l.Course).Where(l => !l.Draft).ToListAsync(ct);

            List<(string Path, DateOnly? Modified)> pages = [.. Sections.Select(s => (s, (DateOnly?)null))];
            foreach (DanceStyle dance in catalog.Dances.OrderBy(d => d.Name))
            {
                string slug = Uri.EscapeDataString(dance.Slug);
                pages.Add((slug, null));
                pages.AddRange(catalog.Figures.Where(f => f.Dance == dance.Id).OrderBy(f => f.Id)
                    .Select(f => ($"{slug}/pasjes/{Uri.EscapeDataString(f.Id)}", (DateOnly?)null)));
                pages.AddRange(lessons.Where(l => l.Course?.Dance == dance.Id).OrderBy(l => l.Id)
                    .Select(l => ($"{slug}/lessen/{l.Id}", l.Date)));
            }

            pages.AddRange(moments.OrderByDescending(m => m.Date).Select(m => ($"dagboek/{Uri.EscapeDataString(m.Slug)}", (DateOnly?)m.Date)));

            StringBuilder text = new();
            using (XmlWriter xml = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
            {
                xml.WriteStartElement("urlset", Namespace);
                foreach ((string path, DateOnly? modified) in pages)
                {
                    xml.WriteStartElement("url", Namespace);
                    xml.WriteElementString("loc", Namespace, site + path);
                    if (modified is DateOnly date)
                    {
                        xml.WriteElementString("lastmod", Namespace, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    }

                    xml.WriteEndElement();
                }

                xml.WriteEndElement();
            }

            context.Response.Headers.CacheControl = "public, max-age=3600";
            return Results.Text("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + text, "application/xml; charset=utf-8", Encoding.UTF8);
        });
    }

    // Behind the proxy the scheme and host come from X-Forwarded-* (Program.cs).
    private static string Site(HttpContext context) => $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/";
}
