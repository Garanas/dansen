using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace DanceVisualiser.Server.Api;

/// <summary>For search engines: <see cref="ApiRoutes.Sitemap"/> lists every page worth finding (the sections,
/// every style and figure, every lesson and moment), <see cref="ApiRoutes.Robots"/> keeps them out of Beheer,
/// the editor and the API, the photos excepted.</summary>
internal static class SearchEndpoints
{
    /// <summary>The pages of the app that are the same for everyone, as DansenPages knows them.</summary>
    private static readonly string[] Sections = ["", "dagboek", "stijlen", "plekken", "muziek", "tips", "oefenen", "uitleg"];

    public static void MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Robots, (HttpContext context) => SitePages.Robots(context, ApiRoutes.Sitemap, "/beheer", "/editor"));

        app.MapGet(ApiRoutes.Sitemap, async (HttpContext context, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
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

            return SitePages.Sitemap(context, pages);
        });
    }
}
