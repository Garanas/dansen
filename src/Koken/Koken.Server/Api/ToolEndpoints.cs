using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace Koken.Server.Api;

/// <summary>What is needed in the kitchen: anyone may read it, only the administrator may change it.</summary>
internal static class ToolEndpoints
{
    public static void MapToolEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Tools.Base, async (KokenDb db, CancellationToken ct) =>
        {
            List<Tool> tools = await db.Tools.AsNoTracking().ToListAsync(ct);
            return Results.Ok(tools.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(t => t.ToDto()).ToList());
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Tools.Base, async (ToolInput input, KokenDb db, CancellationToken ct) =>
        {
            if (await Check(input, null, db, ct) is { } problem)
            {
                return problem;
            }

            Tool tool = new() { Name = input.Name.Trim() };
            db.Tools.Add(tool);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Tools.For(tool.Id), tool.ToDto());
        });

        admin.MapPut(ApiRoutes.Tools.ById, async (int id, ToolInput input, KokenDb db, CancellationToken ct) =>
        {
            Tool? tool = await db.Tools.FindAsync([id], ct);
            if (tool is null)
            {
                return Results.NotFound();
            }

            if (await Check(input, id, db, ct) is { } problem)
            {
                return problem;
            }

            tool.Name = input.Name.Trim();
            await db.SaveChangesAsync(ct);
            return Results.Ok(tool.ToDto());
        });

        admin.MapDelete(ApiRoutes.Tools.ById, async (int id, KokenDb db, CancellationToken ct) =>
        {
            Tool? tool = await db.Tools.FindAsync([id], ct);
            if (tool is null)
            {
                return Results.NotFound();
            }

            if (await InUse.By(db, db.RecipeTools.Where(t => t.ToolId == id).Select(t => t.RecipeId), tool.Name, ct) is { } problem)
            {
                return problem;
            }

            db.Tools.Remove(tool);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult?> Check(ToolInput input, int? id, KokenDb db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > Limits.Name)
        {
            return Problems.Refuse($"Geef het keukenspul een naam van hooguit {Limits.Name} tekens.", "name");
        }

        List<Tool> others = await db.Tools.AsNoTracking().Where(t => t.Id != id).ToListAsync(ct);
        return others.FirstOrDefault(t => SameName.Is(t.Name, t.Name, input.Name, input.Name)) is Tool same
            ? Problems.Refuse($"Dit keukenspul is er al, als '{same.Name}'.", "name")
            : null;
    }
}
