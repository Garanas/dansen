using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Api;

/// <summary>Courses, lessons and tips: anyone may read, only the administrator may change them.</summary>
internal static class LessonEndpoints
{
    public static void MapLessonEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Courses.Base, async (DanceDb db, CancellationToken ct) =>
        {
            List<Course> courses = await db.Courses.AsNoTracking()
                .Include(c => c.Lessons).ThenInclude(l => l.Tips)
                .Include(c => c.Music)
                .OrderBy(c => c.Name).ToListAsync(ct);
            return Results.Ok(courses.Select(c => c.ToDto()).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Courses.Base, async (CourseInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            if ((Check(input, catalog) ?? await CheckLocation(input.LocationId, db, ct)) is { } problem)
            {
                return problem;
            }

            (List<MusicItem> music, IResult? wrongMusic) = await MusicEndpoints.FindMusic(input.Music, db, ct);
            if (wrongMusic is not null)
            {
                return wrongMusic;
            }

            Course course = new() { Name = input.Name.Trim(), Dance = input.Dance, School = input.School.Trim(), Description = input.Description.Trim(), LocationId = input.LocationId, Music = music };
            db.Courses.Add(course);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Courses.For(course.Id), course.ToDto());
        });

        admin.MapPut(ApiRoutes.Courses.ById, async (int id, CourseInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Course? course = await db.Courses.Include(c => c.Lessons).ThenInclude(l => l.Tips).Include(c => c.Music).FirstOrDefaultAsync(c => c.Id == id, ct);
            if (course is null)
            {
                return Results.NotFound();
            }

            if ((Check(input, catalog) ?? await CheckLocation(input.LocationId, db, ct)) is { } problem)
            {
                return problem;
            }

            if (input.Dance != course.Dance && course.Lessons.Count > 0)
            {
                return Refuse("Een cursus met lessen houdt zijn dans: de pasjes van de lessen horen bij die dans.", "dance");
            }

            (List<MusicItem> music, IResult? wrongMusic) = await MusicEndpoints.FindMusic(input.Music, db, ct);
            if (wrongMusic is not null)
            {
                return wrongMusic;
            }

            MusicEndpoints.Link(course.Music, music);
            (course.Name, course.Dance, course.School, course.Description, course.LocationId) = (input.Name.Trim(), input.Dance, input.School.Trim(), input.Description.Trim(), input.LocationId);
            await db.SaveChangesAsync(ct);
            return Results.Ok(course.ToDto());
        });

        admin.MapDelete(ApiRoutes.Courses.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Courses.Where(c => c.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        admin.MapPost(ApiRoutes.Lessons.Base, async (LessonInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Course? course = await db.Courses.FindAsync([input.CourseId], ct);
            if (course is null)
            {
                return Refuse("Die cursus bestaat niet.", "courseId");
            }

            if (Check(input, course, catalog) is { } problem)
            {
                return problem;
            }

            Lesson lesson = new() { CourseId = course.Id, Number = input.Number, Date = input.Date, Title = input.Title.Trim(), Notes = input.Notes.Trim(), Figures = [.. input.Figures] };
            db.Lessons.Add(lesson);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Lessons.For(lesson.Id), lesson.ToDto());
        });

        admin.MapPut(ApiRoutes.Lessons.ById, async (int id, LessonInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Lesson? lesson = await db.Lessons.Include(l => l.Course).Include(l => l.Tips).FirstOrDefaultAsync(l => l.Id == id, ct);
            if (lesson?.Course is null)
            {
                return Results.NotFound();
            }

            if (input.CourseId != lesson.CourseId)
            {
                return Refuse("Een les blijft bij zijn cursus.", "courseId");
            }

            if (Check(input, lesson.Course, catalog) is { } problem)
            {
                return problem;
            }

            (lesson.Number, lesson.Date, lesson.Title, lesson.Notes, lesson.Figures) = (input.Number, input.Date, input.Title.Trim(), input.Notes.Trim(), [.. input.Figures]);
            await db.SaveChangesAsync(ct);
            return Results.Ok(lesson.ToDto());
        });

        admin.MapDelete(ApiRoutes.Lessons.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Lessons.Where(l => l.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        admin.MapPost(ApiRoutes.Tips.Base, async (TipInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Lesson? lesson = await db.Lessons.Include(l => l.Course).FirstOrDefaultAsync(l => l.Id == input.LessonId, ct);
            if (lesson?.Course is null)
            {
                return Refuse("Die les bestaat niet.", "lessonId");
            }

            if (Check(input, lesson.Course, catalog) is { } problem)
            {
                return problem;
            }

            Tip tip = new()
            {
                LessonId = lesson.Id,
                Figure = string.IsNullOrEmpty(input.Figure) ? null : input.Figure,
                Count = input.Count,
                Role = input.Role,
                Category = input.Category.Trim(),
                Text = input.Text.Trim(),
                Featured = input.Featured,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            db.Tips.Add(tip);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Tips.For(tip.Id), tip.ToDto());
        });

        admin.MapPut(ApiRoutes.Tips.ById, async (int id, TipInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Tip? tip = await db.Tips.Include(t => t.Lesson).ThenInclude(l => l!.Course).FirstOrDefaultAsync(t => t.Id == id, ct);
            if (tip?.Lesson?.Course is null)
            {
                return Results.NotFound();
            }

            if (input.LessonId != tip.LessonId)
            {
                return Refuse("Een tip blijft bij zijn les.", "lessonId");
            }

            if (Check(input, tip.Lesson.Course, catalog) is { } problem)
            {
                return problem;
            }

            tip.Figure = string.IsNullOrEmpty(input.Figure) ? null : input.Figure;
            (tip.Count, tip.Role, tip.Category, tip.Text, tip.Featured) = (input.Count, input.Role, input.Category.Trim(), input.Text.Trim(), input.Featured);
            await db.SaveChangesAsync(ct);
            return Results.Ok(tip.ToDto());
        });

        admin.MapDelete(ApiRoutes.Tips.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Tips.Where(t => t.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());
    }

    internal static IResult Refuse(string message, string field) =>
        Results.BadRequest(new ProblemDto(message, new Dictionary<string, string> { [field] = message }));

    /// <summary>A course or moment may name a place on the map; it has to exist.</summary>
    internal static async Task<IResult?> CheckLocation(int? id, DanceDb db, CancellationToken ct) =>
        id is null || await db.Locations.AnyAsync(l => l.Id == id, ct) ? null : Refuse("Die plek bestaat niet (meer).", "locationId");

    private static IResult? Check(CourseInput input, Catalog catalog)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > Limits.Name)
        {
            return Refuse($"Geef de cursus een naam van hooguit {Limits.Name} tekens.", "name");
        }

        if (catalog.FindDance(input.Dance) is null)
        {
            return Refuse("Kies een dans.", "dance");
        }

        if (input.School.Length > Limits.Name || input.Description.Length > Limits.Text)
        {
            return Refuse("De tekst is te lang.", "description");
        }

        return null;
    }

    private static IResult? Check(LessonInput input, Course course, Catalog catalog)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > Limits.Name)
        {
            return Refuse($"Geef de les een titel van hooguit {Limits.Name} tekens.", "title");
        }

        if (input.Number is < 1 or > 999)
        {
            return Refuse("Het lesnummer ligt tussen 1 en 999.", "number");
        }

        if (input.Notes.Length > Limits.Text)
        {
            return Refuse("De aantekeningen zijn te lang.", "notes");
        }

        if (input.Figures.Count > 30)
        {
            return Refuse("Hooguit 30 pasjes per les.", "figures");
        }

        foreach (string figure in input.Figures)
        {
            if (catalog.FindFigure(course.Dance, figure) is null)
            {
                return Refuse($"Pasje '{figure}' bestaat niet bij deze dans.", "figures");
            }
        }

        return null;
    }

    private static IResult? Check(TipInput input, Course course, Catalog catalog)
    {
        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > Limits.Tip)
        {
            return Refuse($"Schrijf een tip van hooguit {Limits.Tip} tekens.", "text");
        }

        if (!TipRoles.All.Contains(input.Role))
        {
            return Refuse("Kies beide, leider of volger.", "role");
        }

        if (input.Count is < 1 or > 8)
        {
            return Refuse("Een tel ligt tussen 1 en 8.", "count");
        }

        if (input.Category.Length > Limits.Category)
        {
            return Refuse("De categorie is te lang.", "category");
        }

        if (!string.IsNullOrEmpty(input.Figure) && catalog.FindFigure(course.Dance, input.Figure) is null)
        {
            return Refuse($"Pasje '{input.Figure}' bestaat niet bij deze dans.", "figure");
        }

        return null;
    }
}
