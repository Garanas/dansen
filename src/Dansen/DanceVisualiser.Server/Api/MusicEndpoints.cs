using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace DanceVisualiser.Server.Api;

/// <summary>The music collection: anyone may read it, only the administrator may change it. Moments and
/// courses link to music by id (<see cref="FindMusic"/>).</summary>
internal static class MusicEndpoints
{
    public static void MapMusicEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Music.Base, async (DanceDb db, CancellationToken ct) =>
        {
            List<MusicItem> music = await db.Music.AsNoTracking().ToListAsync(ct);
            return Results.Ok(music.OrderBy(m => m.Title, StringComparer.OrdinalIgnoreCase).Select(m => m.ToDto()).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Music.Lookup, async (MusicLookupInput input, MusicLookup lookup, CancellationToken ct) =>
        {
            if (MusicLink.Parse(input.Url) is not MusicLink link)
            {
                return NotALink();
            }

            MusicLookup.Found? found = await lookup.FindAsync(link, ct);
            return Results.Ok(new MusicLookupDto(link.Url, link.Provider, link.Kind, found?.Title ?? "", found?.Artist ?? "", found?.ThumbnailUrl));
        });

        admin.MapPost(ApiRoutes.Music.Base, async (MusicInput input, DanceDb db, Catalog catalog, MusicLookup lookup, PhotoStore photos, CancellationToken ct) =>
        {
            if (Check(input, catalog) is { } problem)
            {
                return problem;
            }

            MusicLink link = MusicLink.Parse(input.Url)!;
            if (await Duplicate(link, null, db, ct) is { } duplicate)
            {
                return duplicate;
            }

            MusicItem music = new() { Url = link.Url, Provider = link.Provider, Kind = link.Kind, Title = "", CreatedAt = DateTimeOffset.UtcNow };
            Apply(music, input);
            music.Thumbnail = await CopyPicture(link, lookup, photos, ct);
            db.Music.Add(music);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Music.For(music.Id), music.ToDto());
        });

        admin.MapPut(ApiRoutes.Music.ById, async (int id, MusicInput input, DanceDb db, Catalog catalog, MusicLookup lookup, PhotoStore photos, CancellationToken ct) =>
        {
            MusicItem? music = await db.Music.FindAsync([id], ct);
            if (music is null)
            {
                return Results.NotFound();
            }

            if (Check(input, catalog) is { } problem)
            {
                return problem;
            }

            MusicLink link = MusicLink.Parse(input.Url)!;
            if (await Duplicate(link, id, db, ct) is { } duplicate)
            {
                return duplicate;
            }

            // A new link gets a new picture; one that had none tries again.
            string? oldThumbnail = music.Thumbnail;
            if (link.Url != music.Url || music.Thumbnail is null)
            {
                music.Thumbnail = await CopyPicture(link, lookup, photos, ct);
            }

            (music.Url, music.Provider, music.Kind) = (link.Url, link.Provider, link.Kind);
            Apply(music, input);
            await db.SaveChangesAsync(ct);
            if (oldThumbnail != music.Thumbnail)
            {
                await DiaryEndpoints.ForgetPhoto(oldThumbnail, db, photos, ct);
            }

            return Results.Ok(music.ToDto());
        });

        // Moments and courses lose the link to it (the join rows cascade) and keep everything else.
        admin.MapDelete(ApiRoutes.Music.ById, async (int id, DanceDb db, PhotoStore photos, CancellationToken ct) =>
        {
            MusicItem? music = await db.Music.FindAsync([id], ct);
            if (music is null)
            {
                return Results.NotFound();
            }

            db.Music.Remove(music);
            await db.SaveChangesAsync(ct);
            await DiaryEndpoints.ForgetPhoto(music.Thumbnail, db, photos, ct);
            return Results.NoContent();
        });
    }

    /// <summary>The music a moment or course links to, tracked so it can be put in its list; or the problem
    /// when an id is unknown or there are too many.</summary>
    internal static async Task<(List<MusicItem> Music, IResult? Problem)> FindMusic(IReadOnlyList<int>? ids, DanceDb db, CancellationToken ct)
    {
        List<int> wanted = ids?.Distinct().ToList() ?? [];
        if (wanted.Count > Limits.MusicLinks)
        {
            return ([], LessonEndpoints.Refuse($"Hooguit {Limits.MusicLinks} muziekstukken.", "music"));
        }

        List<MusicItem> music = wanted.Count == 0 ? [] : await db.Music.Where(m => wanted.Contains(m.Id)).ToListAsync(ct);
        return music.Count == wanted.Count
            ? (music, null)
            : ([], LessonEndpoints.Refuse("Dat muziekstuk bestaat niet (meer).", "music"));
    }

    /// <summary>Makes <paramref name="list"/> hold exactly <paramref name="music"/>; EF Core writes the join rows.</summary>
    internal static void Link(List<MusicItem> list, List<MusicItem> music)
    {
        list.RemoveAll(m => !music.Contains(m));
        list.AddRange(music.Where(m => !list.Contains(m)));
    }

    private static void Apply(MusicItem music, MusicInput input)
    {
        music.Title = input.Title.Trim();
        music.Artist = input.Artist.Trim();
        music.Dance = string.IsNullOrEmpty(input.Dance) ? null : input.Dance;
        music.Tags = Tags(input.Tags);
        music.Note = input.Note.Trim().ReplaceLineEndings("\n");
    }

    /// <summary>Lower case, trimmed, each once, in the order given.</summary>
    internal static List<string> Tags(IReadOnlyList<string>? tags) =>
        [.. (tags ?? []).Select(t => t.Trim().ToLowerInvariant()).Where(t => t.Length > 0).Distinct()];

    private static async Task<string?> CopyPicture(MusicLink link, MusicLookup lookup, PhotoStore photos, CancellationToken ct)
    {
        if (await lookup.FindAsync(link, ct) is not { ThumbnailUrl: string url })
        {
            return null;
        }

        await using Stream? picture = await lookup.PictureAsync(url, ct);
        return picture is null ? null : (await photos.SaveAsync(picture, ct)).Name;
    }

    private static async Task<IResult?> Duplicate(MusicLink link, int? self, DanceDb db, CancellationToken ct) =>
        await db.Music.AsNoTracking().FirstOrDefaultAsync(m => m.Url == link.Url && m.Id != self, ct) is MusicItem other
            ? LessonEndpoints.Refuse($"Deze link staat er al in, als '{other.Title}'.", "url")
            : null;

    private static IResult NotALink() =>
        LessonEndpoints.Refuse("Plak een link naar een nummer, album of playlist op YouTube, Spotify of Tidal.", "url");

    private static IResult? Check(MusicInput input, Catalog catalog)
    {
        if (MusicLink.Parse(input.Url) is null)
        {
            return NotALink();
        }

        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"Geef de muziek een titel van hooguit {Limits.Name} tekens.", "title");
        }

        if (input.Artist.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"De artiest is hooguit {Limits.Name} tekens.", "artist");
        }

        if (!string.IsNullOrEmpty(input.Dance) && catalog.FindDance(input.Dance) is null)
        {
            return LessonEndpoints.Refuse("Die dans bestaat niet.", "dance");
        }

        List<string> tags = Tags(input.Tags);
        if (tags.Count > Limits.Tags || tags.Any(t => t.Length > Limits.Tag))
        {
            return LessonEndpoints.Refuse($"Hooguit {Limits.Tags} labels van elk {Limits.Tag} tekens.", "tags");
        }

        if (input.Note.Length > Limits.Tip)
        {
            return LessonEndpoints.Refuse($"De notitie is hooguit {Limits.Tip} tekens.", "note");
        }

        return null;
    }
}
