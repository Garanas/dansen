using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace Koken.Server.Api;

/// <summary>The units: a new one ("bosje") is added on the site, without a new version of it. Anyone may read
/// them, only the administrator may change them.</summary>
internal static class UnitEndpoints
{
    public static void MapUnitEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Units.Base, async (KokenDb db, CancellationToken ct) =>
        {
            List<Unit> units = await db.Units.AsNoTracking().OrderBy(u => u.Id).ToListAsync(ct);
            return Results.Ok(units.Select(u => u.ToDto()).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Units.Base, async (UnitInput input, KokenDb db, CancellationToken ct) =>
        {
            if (await Check(input, null, db, ct) is { } problem)
            {
                return problem;
            }

            Unit unit = new() { Name = "", Plural = "", Kind = "" };
            Apply(unit, input);
            db.Units.Add(unit);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Units.For(unit.Id), unit.ToDto());
        });

        admin.MapPut(ApiRoutes.Units.ById, async (int id, UnitInput input, KokenDb db, CancellationToken ct) =>
        {
            Unit? unit = await db.Units.FindAsync([id], ct);
            if (unit is null)
            {
                return Results.NotFound();
            }

            if (await Check(input, id, db, ct) is { } problem)
            {
                return problem;
            }

            Apply(unit, input);
            await db.SaveChangesAsync(ct);
            return Results.Ok(unit.ToDto());
        });

        admin.MapDelete(ApiRoutes.Units.ById, async (int id, KokenDb db, CancellationToken ct) =>
        {
            Unit? unit = await db.Units.FindAsync([id], ct);
            if (unit is null)
            {
                return Results.NotFound();
            }

            if (await InUse.By(db, db.RecipeIngredients.Where(l => l.UnitId == id).Select(l => l.RecipeId), unit.Name, ct) is { } problem)
            {
                return problem;
            }

            db.Units.Remove(unit);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static void Apply(Unit unit, UnitInput input)
    {
        unit.Name = input.Name.Trim();
        unit.Plural = string.IsNullOrWhiteSpace(input.Plural) ? unit.Name : input.Plural.Trim();
        unit.Kind = input.Kind;
        unit.Factor = input.Kind == UnitKinds.Count ? null : input.Factor;
    }

    private static async Task<IResult?> Check(UnitInput input, int? id, KokenDb db, CancellationToken ct)
    {
        // One word: that is how "2 bosjes peterselie" is read.
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > Limits.Name || input.Name.Trim().Any(char.IsWhiteSpace))
        {
            return Problems.Refuse($"Geef de eenheid een naam van één woord, hooguit {Limits.Name} tekens.", "name");
        }

        if (input.Plural.Trim().Length > Limits.Name || input.Plural.Trim().Any(char.IsWhiteSpace))
        {
            return Problems.Refuse($"Het meervoud is één woord van hooguit {Limits.Name} tekens.", "plural");
        }

        if (!UnitKinds.All.Contains(input.Kind))
        {
            return Problems.Refuse("Kies gewicht, inhoud of aantal.", "kind");
        }

        if (input.Kind != UnitKinds.Count && !(input.Factor is > 0 and <= Limits.Amount))
        {
            return Problems.Refuse(input.Kind == UnitKinds.Weight ? "Hoeveel gram is dit?" : "Hoeveel milliliter is dit?", "factor");
        }

        List<Unit> others = await db.Units.AsNoTracking().Where(u => u.Id != id).ToListAsync(ct);
        return others.FirstOrDefault(u => SameName.Is(u.Name, u.Plural, input.Name, input.Plural)) is Unit same
            ? Problems.Refuse($"Deze eenheid is er al, als '{same.Name}'.", "name")
            : null;
    }
}
