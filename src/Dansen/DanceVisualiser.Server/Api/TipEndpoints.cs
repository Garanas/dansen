using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace DanceVisualiser.Server.Api;

/// <summary>Tips and the people they come from. Anyone may read the tips (with the name and role of their
/// person); the list of people and every change are for the administrator. Lessons and moments link to tips
/// by id (<see cref="FindTips"/>).</summary>
internal static class TipEndpoints
{
    public static void MapTipEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Tips.Base, async (HttpContext context, DanceDb db, CancellationToken ct) =>
        {
            bool drafts = context.SeesDrafts();
            List<Tip> tips = await Load(db.Tips.AsNoTracking()).ToListAsync(ct);
            return Results.Ok(tips.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Select(t => t.ToDto(links: true, drafts)).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Tips.Base, async (TipInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Tip tip = new() { Text = "", Role = TipRoles.Both, CreatedAt = DateTimeOffset.UtcNow };
            if (await SaveAsync(tip, input, db, catalog, ct) is { } problem)
            {
                return problem;
            }

            db.Tips.Add(tip);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Tips.For(tip.Id), tip.ToDto(links: true));
        });

        admin.MapPut(ApiRoutes.Tips.ById, async (int id, TipInput input, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            Tip? tip = await Load(db.Tips).FirstOrDefaultAsync(t => t.Id == id, ct);
            if (tip is null)
            {
                return Results.NotFound();
            }

            if (await SaveAsync(tip, input, db, catalog, ct) is { } problem)
            {
                return problem;
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(tip.ToDto(links: true));
        });

        // Its links to lessons and moments go with it (the join rows cascade).
        admin.MapDelete(ApiRoutes.Tips.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.Tips.Where(t => t.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        admin.MapGet(ApiRoutes.People.Base, async (DanceDb db, CancellationToken ct) =>
        {
            List<Person> people = await db.People.AsNoTracking().ToListAsync(ct);
            return Results.Ok(people.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(p => p.ToDto()).ToList());
        });

        admin.MapPost(ApiRoutes.People.Base, async (PersonInput input, DanceDb db, CancellationToken ct) =>
        {
            if (Check(input) is { } problem)
            {
                return problem;
            }

            Person person = new() { Name = input.Name.Trim(), Role = input.Role.Trim() };
            db.People.Add(person);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.People.For(person.Id), person.ToDto());
        });

        admin.MapPut(ApiRoutes.People.ById, async (int id, PersonInput input, DanceDb db, CancellationToken ct) =>
        {
            Person? person = await db.People.FindAsync([id], ct);
            if (person is null)
            {
                return Results.NotFound();
            }

            if (Check(input) is { } problem)
            {
                return problem;
            }

            (person.Name, person.Role) = (input.Name.Trim(), input.Role.Trim());
            await db.SaveChangesAsync(ct);
            return Results.Ok(person.ToDto());
        });

        // Their tips stay, without a name (ON DELETE SET NULL).
        admin.MapDelete(ApiRoutes.People.ById, async (int id, DanceDb db, CancellationToken ct) =>
            await db.People.Where(p => p.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());
    }

    /// <summary>Tips with what <see cref="Tip.ToDto"/> needs: the person, and the lessons (with their course,
    /// for the dance) and moments they are linked to.</summary>
    private static IQueryable<Tip> Load(IQueryable<Tip> tips) =>
        tips.Include(t => t.Person).Include(t => t.Lessons).ThenInclude(l => l.Course).Include(t => t.Moments).AsSplitQuery();

    /// <summary>Checks <paramref name="input"/> and copies it into <paramref name="tip"/>; a problem leaves the tip
    /// for the caller to throw away.</summary>
    private static async Task<IResult?> SaveAsync(Tip tip, TipInput input, DanceDb db, Catalog catalog, CancellationToken ct)
    {
        if (Check(input, catalog) is { } problem)
        {
            return problem;
        }

        Person? person = input.PersonId is int personId ? await db.People.FindAsync([personId], ct) : null;
        if (input.PersonId is not null && person is null)
        {
            return LessonEndpoints.Refuse("Die persoon bestaat niet (meer).", "personId");
        }

        string? dance = string.IsNullOrEmpty(input.Dance) ? null : input.Dance;
        List<Lesson>? lessons = null;
        if (input.Lessons is not null)
        {
            List<int> wanted = input.Lessons.Distinct().ToList();
            if (wanted.Count > Limits.TipLinks)
            {
                return LessonEndpoints.Refuse($"Hooguit {Limits.TipLinks} lessen per tip.", "lessons");
            }

            lessons = await db.Lessons.Include(l => l.Course).Where(l => wanted.Contains(l.Id)).ToListAsync(ct);
            if (lessons.Count != wanted.Count)
            {
                return LessonEndpoints.Refuse("Die les bestaat niet (meer).", "lessons");
            }

            if (dance is not null && lessons.Any(l => l.Course!.Dance != dance))
            {
                return LessonEndpoints.Refuse("Deze tip hoort bij een andere dans dan die les.", "lessons");
            }
        }
        else if (dance is not null && tip.Lessons.Any(l => l.Course?.Dance != dance))
        {
            return LessonEndpoints.Refuse("Deze tip hangt aan een les van een andere dans.", "dance");
        }

        List<Moment>? moments = null;
        if (input.Moments is not null)
        {
            List<int> wanted = input.Moments.Distinct().ToList();
            if (wanted.Count > Limits.TipLinks)
            {
                return LessonEndpoints.Refuse($"Hooguit {Limits.TipLinks} momenten per tip.", "moments");
            }

            moments = await db.Moments.Where(m => wanted.Contains(m.Id)).ToListAsync(ct);
            if (moments.Count != wanted.Count)
            {
                return LessonEndpoints.Refuse("Dat moment bestaat niet (meer).", "moments");
            }

            if (dance is not null && moments.Any(m => m.Dance is not null && m.Dance != dance))
            {
                return LessonEndpoints.Refuse("Deze tip hoort bij een andere dans dan dat moment.", "moments");
            }
        }
        else if (dance is not null && tip.Moments.Any(m => m.Dance is not null && m.Dance != dance))
        {
            return LessonEndpoints.Refuse("Deze tip hangt aan een moment van een andere dans.", "dance");
        }

        tip.Kind = input.Kind;
        tip.Text = input.Text.Trim().ReplaceLineEndings("\n");
        tip.Person = person;
        tip.Dance = dance;
        tip.Figure = string.IsNullOrEmpty(input.Figure) ? null : input.Figure;
        (tip.Count, tip.Role, tip.Category, tip.Featured) = (input.Count, input.Role, input.Category.Trim(), input.Featured);
        if (lessons is not null)
        {
            Link(tip.Lessons, lessons);
        }

        if (moments is not null)
        {
            Link(tip.Moments, moments);
        }

        return null;
    }

    /// <summary>The tips with these ids, for a lesson or moment of <paramref name="dance"/> (none: any dance).
    /// Null ids give null: the links stay as they are.</summary>
    internal static async Task<(List<Tip>? Tips, IResult? Problem)> FindTips(IReadOnlyList<int>? ids, string? dance, DanceDb db, CancellationToken ct)
    {
        if (ids is null)
        {
            return (null, null);
        }

        List<int> wanted = ids.Distinct().ToList();
        if (wanted.Count > Limits.TipLinks)
        {
            return (null, LessonEndpoints.Refuse($"Hooguit {Limits.TipLinks} tips.", "tips"));
        }

        List<Tip> tips = wanted.Count == 0 ? [] : await db.Tips.Include(t => t.Person).Where(t => wanted.Contains(t.Id)).ToListAsync(ct);
        if (tips.Count != wanted.Count)
        {
            return (null, LessonEndpoints.Refuse("Die tip bestaat niet (meer).", "tips"));
        }

        if (dance is not null && tips.FirstOrDefault(t => t.Dance is not null && t.Dance != dance) is Tip other)
        {
            return (null, LessonEndpoints.Refuse($"De tip '{Short(other.Text)}' hoort bij een andere dans.", "tips"));
        }

        return (tips, null);
    }

    /// <summary>Makes <paramref name="list"/> hold exactly <paramref name="items"/>; EF Core writes the join rows.</summary>
    internal static void Link<T>(List<T> list, List<T> items)
    {
        list.RemoveAll(x => !items.Contains(x));
        list.AddRange(items.Where(x => !list.Contains(x)));
    }

    private static string Short(string text) => text.Length <= 40 ? text : text[..40] + "…";

    private static IResult? Check(TipInput input, Catalog catalog)
    {
        if (!TipKinds.All.Contains(input.Kind))
        {
            return LessonEndpoints.Refuse("Kies tip of quote.", "kind");
        }

        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > Limits.Tip)
        {
            return LessonEndpoints.Refuse($"Schrijf een tekst van hooguit {Limits.Tip} tekens.", "text");
        }

        if (!TipRoles.All.Contains(input.Role))
        {
            return LessonEndpoints.Refuse("Kies beide, leider of volger.", "role");
        }

        if (input.Count is < 1 or > 8)
        {
            return LessonEndpoints.Refuse("Een tel ligt tussen 1 en 8.", "count");
        }

        if (input.Category.Length > Limits.Category)
        {
            return LessonEndpoints.Refuse("De categorie is te lang.", "category");
        }

        if (!string.IsNullOrEmpty(input.Dance) && catalog.FindDance(input.Dance) is null)
        {
            return LessonEndpoints.Refuse("Die dans bestaat niet.", "dance");
        }

        if (!string.IsNullOrEmpty(input.Figure))
        {
            if (string.IsNullOrEmpty(input.Dance))
            {
                return LessonEndpoints.Refuse("Kies eerst de dans van het pasje.", "dance");
            }

            if (catalog.FindFigure(input.Dance, input.Figure) is null)
            {
                return LessonEndpoints.Refuse($"Pasje '{input.Figure}' bestaat niet bij deze dans.", "figure");
            }
        }

        return null;
    }

    private static IResult? Check(PersonInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > Limits.Name)
        {
            return LessonEndpoints.Refuse($"Geef de persoon een naam van hooguit {Limits.Name} tekens.", "name");
        }

        if (input.Role.Length > Limits.Category)
        {
            return LessonEndpoints.Refuse($"De rol is hooguit {Limits.Category} tekens.", "role");
        }

        return null;
    }
}
