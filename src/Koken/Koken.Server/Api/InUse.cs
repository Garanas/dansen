using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Api;

namespace Koken.Server.Api;

internal static class InUse
{
    /// <summary>409 with the recipes that still use an ingredient, unit or tool, or null when none does.</summary>
    /// <param name="recipes">The ids of the recipes that use it.</param>
    public static async Task<IResult?> By(KokenDb db, IQueryable<int> recipes, string name, CancellationToken ct)
    {
        List<string> titles = await db.Recipes.Where(r => recipes.Contains(r.Id)).OrderBy(r => r.Title).Select(r => r.Title).ToListAsync(ct);
        if (titles.Count == 0)
        {
            return null;
        }

        string where = titles.Count <= 3 ? string.Join(", ", titles) : $"{string.Join(", ", titles.Take(3))} en nog {titles.Count - 3}";
        return Results.Conflict(new ProblemDto($"'{name}' wordt nog gebruikt: {where}."));
    }
}
