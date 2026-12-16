using System.Linq.Expressions;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Api;

namespace Koken.Server.Api;

internal static class InUse
{
    /// <summary>409 with the recipes that still use an ingredient or unit, or null when none does.</summary>
    public static async Task<IResult?> By(KokenDb db, Expression<Func<RecipeIngredient, bool>> uses, string name, CancellationToken ct)
    {
        IQueryable<int> recipes = db.RecipeIngredients.Where(uses).Select(l => l.RecipeId);
        List<string> titles = await db.Recipes.Where(r => recipes.Contains(r.Id)).OrderBy(r => r.Title).Select(r => r.Title).ToListAsync(ct);
        if (titles.Count == 0)
        {
            return null;
        }

        string where = titles.Count <= 3 ? string.Join(", ", titles) : $"{string.Join(", ", titles.Take(3))} en nog {titles.Count - 3}";
        return Results.Conflict(new ProblemDto($"'{name}' wordt nog gebruikt: {where}."));
    }
}
