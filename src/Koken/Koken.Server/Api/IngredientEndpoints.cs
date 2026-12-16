using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Api;
using Sites.Server;

namespace Koken.Server.Api;

/// <summary>The ingredients, the herbs among them: anyone may read them (the shopping list recognizes them), only the administrator
/// may change them.</summary>
internal static class IngredientEndpoints
{
    public static void MapIngredientEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Ingredients.Base, async (KokenDb db, CancellationToken ct) =>
        {
            List<Ingredient> ingredients = await db.Ingredients.AsNoTracking().ToListAsync(ct);
            return Results.Ok(ingredients.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Select(i => i.ToDto()).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Ingredients.Base, async (IngredientInput input, KokenDb db, CancellationToken ct) =>
        {
            if (await Check(input, null, db, ct) is { } problem)
            {
                return problem;
            }

            Ingredient ingredient = new() { Name = "", Plural = "", Aisle = "" };
            Apply(ingredient, input);
            db.Ingredients.Add(ingredient);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Ingredients.For(ingredient.Id), ingredient.ToDto());
        });

        admin.MapPut(ApiRoutes.Ingredients.ById, async (int id, IngredientInput input, KokenDb db, CancellationToken ct) =>
        {
            Ingredient? ingredient = await db.Ingredients.FindAsync([id], ct);
            if (ingredient is null)
            {
                return Results.NotFound();
            }

            if (await Check(input, id, db, ct) is { } problem)
            {
                return problem;
            }

            Apply(ingredient, input);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ingredient.ToDto());
        });

        admin.MapDelete(ApiRoutes.Ingredients.ById, async (int id, KokenDb db, CancellationToken ct) =>
        {
            Ingredient? ingredient = await db.Ingredients.FindAsync([id], ct);
            if (ingredient is null)
            {
                return Results.NotFound();
            }

            if (await InUse.By(db, db.RecipeIngredients.Where(l => l.IngredientId == id).Select(l => l.RecipeId), ingredient.Name, ct) is { } problem)
            {
                return problem;
            }

            db.Ingredients.Remove(ingredient);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static void Apply(Ingredient ingredient, IngredientInput input)
    {
        ingredient.Name = input.Name.Trim();
        ingredient.Plural = string.IsNullOrWhiteSpace(input.Plural) ? ingredient.Name : input.Plural.Trim();
        ingredient.Aisle = input.Aisle;
        ingredient.Herb = input.Herb ?? ingredient.Herb;
    }

    private static async Task<IResult?> Check(IngredientInput input, int? id, KokenDb db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > Limits.Name)
        {
            return Problems.Refuse($"Geef het {(input.Herb == true ? "kruid" : "ingrediënt")} een naam van hooguit {Limits.Name} tekens.", "name");
        }

        if (input.Plural.Trim().Length > Limits.Name)
        {
            return Problems.Refuse($"Het meervoud is hooguit {Limits.Name} tekens.", "plural");
        }

        if (!Aisles.All.Contains(input.Aisle))
        {
            return Problems.Refuse("Kies een van de schappen.", "aisle");
        }

        // "Uien" while there is "ui" would split one ingredient over two lines of the shopping list. Compared here
        // and not in SQLite, which does not fold "é" or "Ë".
        List<Ingredient> others = await db.Ingredients.AsNoTracking().Where(i => i.Id != id).ToListAsync(ct);
        return others.FirstOrDefault(i => SameName.Is(i.Name, i.Plural, input.Name, input.Plural)) is Ingredient same
            ? Problems.Refuse(same.Herb ? $"Dit is er al, als kruid '{same.Name}'." : $"Dit ingrediënt is er al, als '{same.Name}'.", "name")
            : null;
    }
}

internal static class SameName
{
    /// <summary>Whether a new name or plural is already the name or plural of another, apart from capitals and accents.</summary>
    public static bool Is(string name, string plural, string newName, string newPlural)
    {
        string[] taken = [PlainText.Fold(name), PlainText.Fold(plural)];
        return taken.Contains(PlainText.Fold(newName)) || taken.Contains(PlainText.Fold(newPlural));
    }
}
