using System.Text;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Api;

/// <summary>The diary (moments), the places on the map, the profile and the photos: anyone may read, only the
/// administrator may change them.</summary>
internal static class DiaryEndpoints
{
    public static void MapDiaryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Moments.Base, async (HttpContext context, DanceDb db, CancellationToken ct) =>
        {
            bool drafts = context.SeesDrafts();
            List<Moment> moments = await db.Moments.AsNoTracking().Where(m => drafts || !m.Draft).Include(m => m.Music).Include(m => m.Tips).ThenInclude(t => t.Person)
                .AsSplitQuery().ToListAsync(ct);
            return Results.Ok(moments.OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).Select(m => m.ToDto()).ToList());
        });

        app.MapGet(ApiRoutes.Locations.Base, async (DanceDb db, CancellationToken ct) =>
        {
            List<Location> locations = await db.Locations.AsNoTracking().ToListAsync(ct);
            return Results.Ok(locations.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Select(l => l.ToDto()).ToList());
        });

        app.MapGet(ApiRoutes.Profile.Base, async (DanceDb db, CancellationToken ct) =>
            Results.Ok((await db.Profiles.AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct))?.ToDto() ?? ProfileDto.Empty));

        // A photo's name is random and never reused, so the browser may keep it for good.
        app.MapGet(ApiRoutes.Photos.ByName, (string name, PhotoStore photos, HttpContext context) =>
        {
            if (photos.Find(name) is not string path)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(path, PhotoStore.ContentType(name));
        });

        // Older photos have no small version: then the photo itself, kept only a day so a small version
        // made later is still picked up.
        app.MapGet(ApiRoutes.Photos.SmallByName, (string name, PhotoStore photos, HttpContext context) =>
        {
            if (photos.FindSmall(name) is string small)
            {
                context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                return Results.File(small, PhotoStore.ContentType(small));
            }

            if (photos.Find(name) is not string path)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "public, max-age=86400";
            return Results.File(path, PhotoStore.ContentType(name));
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Moments.Base, async (MomentInput input, DanceDb db, Catalog catalog, PhotoStore photos, CancellationToken ct) =>
        {
            if ((Check(input, catalog, photos) ?? await LessonEndpoints.CheckLocation(input.LocationId, db, ct)) is { } problem)
            {
                return problem;
            }

            (List<MusicItem> music, IResult? wrongMusic) = await MusicEndpoints.FindMusic(input.Music, db, ct);
            if (wrongMusic is not null)
            {
                return wrongMusic;
            }

            (List<Tip>? tips, IResult? wrongTips) = await TipEndpoints.FindTips(input.Tips, NoneIfEmpty(input.Dance), db, ct);
            if (wrongTips is not null)
            {
                return wrongTips;
            }

            Moment moment = new() { Slug = await UniqueSlug(db, input.Date, input.Title, ct), Kind = input.Kind, Title = "", CreatedAt = DateTimeOffset.UtcNow };
            Apply(moment, input);
            MusicEndpoints.Link(moment.Music, music);
            moment.Tips = tips ?? [];
            db.Moments.Add(moment);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Moments.For(moment.Id), moment.ToDto());
        });

        admin.MapPut(ApiRoutes.Moments.ById, async (int id, MomentInput input, DanceDb db, Catalog catalog, PhotoStore photos, CancellationToken ct) =>
        {
            Moment? moment = await db.Moments.Include(m => m.Music).Include(m => m.Tips).ThenInclude(t => t.Person)
                .AsSplitQuery().FirstOrDefaultAsync(m => m.Id == id, ct);
            if (moment is null)
            {
                return Results.NotFound();
            }

            if ((Check(input, catalog, photos) ?? await LessonEndpoints.CheckLocation(input.LocationId, db, ct)) is { } problem)
            {
                return problem;
            }

            (List<MusicItem> music, IResult? wrongMusic) = await MusicEndpoints.FindMusic(input.Music, db, ct);
            if (wrongMusic is not null)
            {
                return wrongMusic;
            }

            (List<Tip>? tips, IResult? wrongTips) = await TipEndpoints.FindTips(input.Tips, NoneIfEmpty(input.Dance), db, ct);
            if (wrongTips is not null)
            {
                return wrongTips;
            }

            string? oldPhoto = moment.Photo;
            Apply(moment, input);
            MusicEndpoints.Link(moment.Music, music);
            if (tips is not null)
            {
                TipEndpoints.Link(moment.Tips, tips);
            }

            await db.SaveChangesAsync(ct);
            await ForgetPhoto(oldPhoto, db, photos, ct);
            return Results.Ok(moment.ToDto());
        });

        admin.MapDelete(ApiRoutes.Moments.ById, async (int id, DanceDb db, PhotoStore photos, CancellationToken ct) =>
        {
            Moment? moment = await db.Moments.FindAsync([id], ct);
            if (moment is null)
            {
                return Results.NotFound();
            }

            db.Moments.Remove(moment);
            await db.SaveChangesAsync(ct);
            await ForgetPhoto(moment.Photo, db, photos, ct);
            return Results.NoContent();
        });

        admin.MapPost(ApiRoutes.Locations.Base, async (LocationInput input, DanceDb db, CancellationToken ct) =>
        {
            if (Check(input) is { } problem)
            {
                return problem;
            }

            Location location = new() { Name = "" };
            Apply(location, input);
            db.Locations.Add(location);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Locations.For(location.Id), location.ToDto());
        });

        admin.MapPut(ApiRoutes.Locations.ById, async (int id, LocationInput input, DanceDb db, CancellationToken ct) =>
        {
            Location? location = await db.Locations.FindAsync([id], ct);
            if (location is null)
            {
                return Results.NotFound();
            }

            if (Check(input) is { } problem)
            {
                return problem;
            }

            Apply(location, input);
            await db.SaveChangesAsync(ct);
            return Results.Ok(location.ToDto());
        });

        // Moments and courses at the place keep their free text and lose the link (ON DELETE SET NULL).
        admin.MapDelete(ApiRoutes.Locations.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Locations.Where(l => l.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        admin.MapPut(ApiRoutes.Profile.Base, async (ProfileDto input, DanceDb db, PhotoStore photos, CancellationToken ct) =>
        {
            if (Check(input, photos) is { } problem)
            {
                return problem;
            }

            Profile? profile = await db.Profiles.OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
            if (profile is null)
            {
                profile = new Profile();
                db.Profiles.Add(profile);
            }

            string? oldPhoto = profile.Photo;
            profile.Name = input.Name.Trim();
            profile.Headline = input.Headline.Trim();
            profile.Intro = input.Intro.Trim();
            profile.Facts = [.. input.Facts.Select(f => f.Trim()).Where(f => f.Length > 0)];
            profile.Photo = input.Photo;
            await db.SaveChangesAsync(ct);
            await ForgetPhoto(oldPhoto, db, photos, ct);
            return Results.Ok(profile.ToDto());
        });

        // The body is the image itself (image/jpeg, image/png or image/webp), not a form: a JSON-only API
        // keeps its SameSite and preflight protection, and no form parsing is needed.
        admin.MapPost(ApiRoutes.Photos.Base, async (HttpRequest request, PhotoStore photos, CancellationToken ct) =>
        {
            if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            {
                return LessonEndpoints.Refuse("Stuur de foto als JPEG, PNG of WebP.", "photo");
            }

            (string? name, string? problem) = await photos.SaveAsync(request.Body, ct);
            return name is null
                ? LessonEndpoints.Refuse(problem!, "photo")
                : Results.Created(ApiRoutes.Photos.For(name), new PhotoDto(name));
        });

        admin.MapPost(ApiRoutes.Photos.SmallByName, async (string name, HttpRequest request, PhotoStore photos, CancellationToken ct) =>
        {
            if (photos.Find(name) is null)
            {
                return Results.NotFound();
            }

            if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            {
                return LessonEndpoints.Refuse("Stuur de foto als JPEG, PNG of WebP.", "photo");
            }

            string? problem = await photos.SaveSmallAsync(name, request.Body, ct);
            return problem is null
                ? Results.Created(ApiRoutes.Photos.SmallFor(name), new PhotoDto(name))
                : LessonEndpoints.Refuse(problem, "photo");
        });
    }

    private static void Apply(Moment moment, MomentInput input)
    {
        moment.Date = input.Date;
        moment.Kind = input.Kind;
        moment.Place = input.Place.Trim();
        moment.Title = input.Title.Trim();
        moment.Text = input.Text.Trim().ReplaceLineEndings("\n");
        moment.Dance = string.IsNullOrEmpty(input.Dance) ? null : input.Dance;
        moment.Figures = moment.Dance is null ? [] : [.. input.Figures.Distinct()];
        moment.Photo = input.Photo;
        moment.LocationId = input.LocationId;
        moment.Draft = input.Draft;
    }

    private static void Apply(Location location, LocationInput input)
    {
        location.Name = input.Name.Trim();
        location.City = input.City.Trim();
        location.Latitude = Math.Round(input.Latitude, 6);
        location.Longitude = Math.Round(input.Longitude, 6);
    }

    /// <summary>Removes a photo nobody shows any more: replaced, or its moment or music deleted.</summary>
    internal static async Task ForgetPhoto(string? name, DanceDb db, PhotoStore photos, CancellationToken ct)
    {
        if (name is null
            || await db.Moments.AnyAsync(m => m.Photo == name, ct)
            || await db.Profiles.AnyAsync(p => p.Photo == name, ct)
            || await db.Music.AnyAsync(m => m.Thumbnail == name, ct))
        {
            return;
        }

        photos.Delete(name);
    }

    /// <summary>"2026-12-05-mijn-eerste-salsafeest", with -2, -3 … when taken.</summary>
    private static async Task<string> UniqueSlug(DanceDb db, DateOnly date, string title, CancellationToken ct)
    {
        string words = Slugify(title);
        string slug = $"{date:yyyy-MM-dd}{(words.Length == 0 ? "" : "-" + words)}";
        string candidate = slug;
        for (int n = 2; await db.Moments.AnyAsync(m => m.Slug == candidate, ct); n++)
        {
            candidate = $"{slug}-{n}";
        }

        return candidate;
    }

    /// <summary>Lower case letters and digits joined by hyphens; Dutch accents dropped (é → e), without
    /// Unicode normalization, which an invariant-globalization container may lack.</summary>
    internal static string Slugify(string title)
    {
        StringBuilder slug = new();
        foreach (char c in title.Trim().ToLowerInvariant())
        {
            char plain = c switch
            {
                'à' or 'á' or 'â' or 'ä' or 'ã' or 'å' => 'a',
                'è' or 'é' or 'ê' or 'ë' => 'e',
                'ì' or 'í' or 'î' or 'ï' => 'i',
                'ò' or 'ó' or 'ô' or 'ö' or 'õ' => 'o',
                'ù' or 'ú' or 'û' or 'ü' => 'u',
                'ç' => 'c',
                'ñ' => 'n',
                'ÿ' => 'y',
                _ => c,
            };
            if (plain is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(plain);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        string result = slug.ToString().Trim('-');
        return result.Length <= 60 ? result : result[..60].TrimEnd('-');
    }

    private static string? NoneIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static IResult? Check(MomentInput input, Catalog catalog, PhotoStore photos)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"Geef het moment een titel van hooguit {Limits.Name} tekens.", "title");
        }

        if (!MomentKinds.All.Contains(input.Kind))
        {
            return LessonEndpoints.Refuse("Kies feest, workshop, oefenen of anders.", "kind");
        }

        if (input.Date.Year is < 1900 or > 2100)
        {
            return LessonEndpoints.Refuse("Kies een datum.", "date");
        }

        if (input.Place.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"De plaats is hooguit {Limits.Name} tekens.", "place");
        }

        if (input.Text.Length > Limits.Story)
        {
            return LessonEndpoints.Refuse($"Het verhaal is hooguit {Limits.Story} tekens.", "text");
        }

        if (!string.IsNullOrEmpty(input.Dance) && catalog.FindDance(input.Dance) is null)
        {
            return LessonEndpoints.Refuse("Die dans bestaat niet.", "dance");
        }

        if (input.Figures.Count > Limits.Figures)
        {
            return LessonEndpoints.Refuse($"Hooguit {Limits.Figures} pasjes per moment.", "figures");
        }

        if (input.Figures.Count > 0 && string.IsNullOrEmpty(input.Dance))
        {
            return LessonEndpoints.Refuse("Kies eerst de dans van de pasjes.", "dance");
        }

        foreach (string figure in input.Figures)
        {
            if (catalog.FindFigure(input.Dance!, figure) is null)
            {
                return LessonEndpoints.Refuse($"Pasje '{figure}' bestaat niet bij deze dans.", "figures");
            }
        }

        return CheckPhoto(input.Photo, photos);
    }

    private static IResult? Check(LocationInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"Geef de plek een naam van hooguit {Limits.Name} tekens.", "name");
        }

        if (input.City.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"De plaats is hooguit {Limits.Name} tekens.", "city");
        }

        if (!double.IsFinite(input.Latitude) || input.Latitude is < -90 or > 90 || !double.IsFinite(input.Longitude) || input.Longitude is < -180 or > 180)
        {
            return LessonEndpoints.Refuse("Zet de plek op de kaart: klik erop of zoek een adres.", "latitude");
        }

        return null;
    }

    private static IResult? Check(ProfileDto input, PhotoStore photos)
    {
        if (input.Name.Length > Limits.Name || input.Headline.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"Naam en kop zijn hooguit {Limits.Name} tekens.", "headline");
        }

        if (input.Intro.Length > Limits.Text)
        {
            return LessonEndpoints.Refuse($"De introductie is hooguit {Limits.Text} tekens.", "intro");
        }

        if (input.Facts.Count > Limits.Facts || input.Facts.Any(f => f.Length > Limits.Fact))
        {
            return LessonEndpoints.Refuse($"Hooguit {Limits.Facts} feitjes van elk {Limits.Fact} tekens.", "facts");
        }

        return CheckPhoto(input.Photo, photos);
    }

    private static IResult? CheckPhoto(string? photo, PhotoStore photos) =>
        photo is null || photos.Find(photo) is not null ? null : LessonEndpoints.Refuse("Die foto bestaat niet (meer): upload hem opnieuw.", "photo");
}
