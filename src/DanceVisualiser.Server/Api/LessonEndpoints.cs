using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Api;

/// <summary>Courses and lessons (with their tips, <see cref="TipEndpoints"/>): anyone may read, only the administrator may change them.</summary>
internal static class LessonEndpoints
{
    public static void MapLessonEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Courses.Base, async (HttpContext context, DanceDb db, CancellationToken ct) =>
        {
            bool drafts = context.SeesDrafts();
            List<Course> courses = await db.Courses.AsNoTracking()
                .Include(c => c.Lessons.Where(l => drafts || !l.Draft)).ThenInclude(l => l.Tips).ThenInclude(t => t.Person)
                .Include(c => c.Music)
                .AsSplitQuery()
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
            Course? course = await db.Courses.Include(c => c.Lessons).ThenInclude(l => l.Tips).ThenInclude(t => t.Person).Include(c => c.Music)
                .AsSplitQuery().FirstOrDefaultAsync(c => c.Id == id, ct);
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

            (List<Tip>? tips, IResult? wrongTips) = await TipEndpoints.FindTips(input.Tips, course.Dance, db, ct);
            if (wrongTips is not null)
            {
                return wrongTips;
            }

            Lesson lesson = new() { CourseId = course.Id, Number = input.Number, Date = input.Date, Title = input.Title.Trim(), Notes = input.Notes.Trim(), Figures = [.. input.Figures], Tips = tips ?? [], Draft = input.Draft };
            db.Lessons.Add(lesson);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Lessons.For(lesson.Id), lesson.ToDto());
        });

        admin.MapPut(ApiRoutes.Lessons.ById, async (int id, LessonInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Lesson? lesson = await db.Lessons.Include(l => l.Course).Include(l => l.Tips).ThenInclude(t => t.Person).FirstOrDefaultAsync(l => l.Id == id, ct);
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

            (List<Tip>? tips, IResult? wrongTips) = await TipEndpoints.FindTips(input.Tips, lesson.Course.Dance, db, ct);
            if (wrongTips is not null)
            {
                return wrongTips;
            }

            if (tips is not null)
            {
                TipEndpoints.Link(lesson.Tips, tips);
            }

            (lesson.Number, lesson.Date, lesson.Title, lesson.Notes, lesson.Figures, lesson.Draft) = (input.Number, input.Date, input.Title.Trim(), input.Notes.Trim(), [.. input.Figures], input.Draft);
            await db.SaveChangesAsync(ct);
            return Results.Ok(lesson.ToDto());
        });

        admin.MapDelete(ApiRoutes.Lessons.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Lessons.Where(l => l.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());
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
}
