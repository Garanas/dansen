using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace Koken.Server.Api;

/// <summary>The recipes: anyone may read them, only the administrator may change them. A recipe is written as a
/// whole, with its lines and steps, in one transaction.</summary>
internal static class RecipeEndpoints
{
    public static void MapRecipeEndpoints(this IEndpointRouteBuilder app)
    {
        // Every recipe at once: the browser searches and filters them itself.
        app.MapGet(ApiRoutes.Recipes.Base, async (KokenDb db, CancellationToken ct) =>
        {
            List<Recipe> recipes = await db.Recipes.AsNoTracking().Include(r => r.Lines).ThenInclude(l => l.Ingredient).ToListAsync(ct);
            return Results.Ok(recipes.OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase).Select(r => r.ToSummary()).ToList());
        });

        app.MapGet(ApiRoutes.Recipes.BySlug, async (string slug, KokenDb db, CancellationToken ct) =>
            await Whole(db).AsNoTracking().FirstOrDefaultAsync(r => r.Slug == slug, ct) is Recipe recipe
                ? Results.Ok(recipe.ToDto())
                : Results.NotFound());

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        admin.MapPost(ApiRoutes.Recipes.Base, async (RecipeInput input, KokenDb db, PhotoStore photos, CancellationToken ct) =>
        {
            if (await Check(input, db, photos, ct) is { } problem)
            {
                return problem;
            }

            Recipe recipe = new()
            {
                Slug = await UniqueSlug(db, input.Title, ct),
                Title = "",
                Category = "",
                CreatedAt = DateTimeOffset.UtcNow,
            };
            Apply(recipe, input);
            db.Recipes.Add(recipe);
            await db.SaveChangesAsync(ct);
            return Results.Created(ApiRoutes.Recipes.For(recipe.Slug), await Read(recipe.Id, db, ct));
        });

        admin.MapPut(ApiRoutes.Recipes.ById, async (int id, RecipeInput input, KokenDb db, PhotoStore photos, CancellationToken ct) =>
        {
            Recipe? recipe = await db.Recipes.Include(r => r.Lines).Include(r => r.Steps).Include(r => r.Tools).FirstOrDefaultAsync(r => r.Id == id, ct);
            if (recipe is null)
            {
                return Results.NotFound();
            }

            if (await Check(input, db, photos, ct) is { } problem)
            {
                return problem;
            }

            List<string> before = Photos(recipe);
            Apply(recipe, input);
            await db.SaveChangesAsync(ct);
            await ForgetPhotos(before, db, photos, ct);
            return Results.Ok(await Read(id, db, ct));
        });

        admin.MapDelete(ApiRoutes.Recipes.ById, async (int id, KokenDb db, PhotoStore photos, CancellationToken ct) =>
        {
            Recipe? recipe = await db.Recipes.Include(r => r.Steps).FirstOrDefaultAsync(r => r.Id == id, ct);
            if (recipe is null)
            {
                return Results.NotFound();
            }

            // Its lines, steps and tools go with it (the database cascades).
            List<string> before = Photos(recipe);
            db.Recipes.Remove(recipe);
            await db.SaveChangesAsync(ct);
            await ForgetPhotos(before, db, photos, ct);
            return Results.NoContent();
        });
    }

    internal static IQueryable<Recipe> Whole(KokenDb db) => db.Recipes
        .Include(r => r.Lines).ThenInclude(l => l.Ingredient)
        .Include(r => r.Lines).ThenInclude(l => l.Unit)
        .Include(r => r.Steps)
        .Include(r => r.Tools).ThenInclude(t => t.Tool);

    /// <summary>The recipe as it was saved, with the ingredients and units it now refers to.</summary>
    private static async Task<RecipeDto> Read(int id, KokenDb db, CancellationToken ct) =>
        (await Whole(db).AsNoTracking().FirstAsync(r => r.Id == id, ct)).ToDto();

    private static void Apply(Recipe recipe, RecipeInput input)
    {
        recipe.Title = input.Title.Trim();
        recipe.Intro = input.Intro.Trim().ReplaceLineEndings("\n");
        recipe.Story = input.Story?.Trim().ReplaceLineEndings("\n") ?? recipe.Story;
        recipe.Category = input.Category;
        recipe.Labels = Labels(input.Labels);
        recipe.Servings = input.Servings;
        recipe.Minutes = input.Minutes;
        recipe.Photo = input.Photo;
        Put(recipe.Lines, input.Lines, i => i.Id, _ => new RecipeIngredient(), (line, i) =>
        {
            line.IngredientId = i.IngredientId;
            line.UnitId = i.Amount is null ? null : i.UnitId;
            line.Amount = i.Amount;
            line.Note = i.Note.Trim();
        });
        Put(recipe.Steps, input.Steps, i => i.Id, i => new RecipeStep { Text = i.Text }, (step, i) =>
        {
            step.Text = i.Text.Trim().ReplaceLineEndings("\n");
            step.Photo = i.Photo;
            step.Tip = i.Tip ?? step.Tip;
            step.Optional = i.Optional ?? step.Optional;
        });
        if (input.ToolIds is not null)
        {
            List<int> tools = [.. input.ToolIds.Distinct()];
            recipe.Tools.RemoveAll(t => !tools.Contains(t.ToolId));
            foreach (int id in tools.Where(id => recipe.Tools.All(t => t.ToolId != id)).ToList())
            {
                recipe.Tools.Add(new RecipeTool { ToolId = id });
            }

            recipe.Tools.ForEach(t => t.Position = tools.IndexOf(t.ToolId) + 1);
        }
    }

    /// <summary>Makes <paramref name="parts"/> what the form sent, in that order. A part the form names by id is
    /// changed, not replaced: the ticks on people's phones point at those ids. An id that is not (or no longer)
    /// of this recipe is a new part.</summary>
    private static void Put<TPart, TInput>(List<TPart> parts, IReadOnlyList<TInput> inputs, Func<TInput, int?> id, Func<TInput, TPart> create, Action<TPart, TInput> apply)
        where TPart : class, IRecipePart
    {
        Dictionary<int, TPart> old = parts.ToDictionary(p => p.Id);
        for (int i = 0; i < inputs.Count; i++)
        {
            TPart? part = null;
            if (id(inputs[i]) is not int known || !old.Remove(known, out part))
            {
                parts.Add(part = create(inputs[i]));
            }

            part.Position = i + 1;
            apply(part, inputs[i]);
        }

        parts.RemoveAll(old.Values.Contains);
    }

    /// <summary>Lower case, trimmed, each once, in the order given.</summary>
    private static List<string> Labels(IReadOnlyList<string> labels) =>
        [.. labels.Select(l => l.Trim().ToLowerInvariant()).Where(l => l.Length > 0).Distinct()];

    private static List<string> Photos(Recipe recipe) =>
        [.. recipe.Steps.Select(s => s.Photo).Append(recipe.Photo).OfType<string>()];

    /// <summary>Deletes the photos no recipe shows any more.</summary>
    private static async Task ForgetPhotos(List<string> names, KokenDb db, PhotoStore photos, CancellationToken ct)
    {
        foreach (string name in names.Distinct())
        {
            if (!await db.Recipes.AnyAsync(r => r.Photo == name, ct) && !await db.RecipeSteps.AnyAsync(s => s.Photo == name, ct))
            {
                photos.Delete(name);
            }
        }
    }

    /// <summary>"boerenkoolstamppot", with -2, -3 … when taken.</summary>
    private static async Task<string> UniqueSlug(KokenDb db, string title, CancellationToken ct)
    {
        string slug = Slug.From(title) is { Length: > 0 } words ? words : "recept";
        string candidate = slug;
        for (int n = 2; await db.Recipes.AnyAsync(r => r.Slug == candidate, ct); n++)
        {
            candidate = $"{slug}-{n}";
        }

        return candidate;
    }

    private static async Task<IResult?> Check(RecipeInput input, KokenDb db, PhotoStore photos, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > Limits.Title)
        {
            return Problems.Refuse($"Geef het recept een naam van hooguit {Limits.Title} tekens.", "title");
        }

        if (input.Intro.Length > Limits.Intro)
        {
            return Problems.Refuse($"De inleiding is hooguit {Limits.Intro} tekens.", "intro");
        }

        if (input.Story?.Length > Limits.Story)
        {
            return Problems.Refuse($"Het verhaal is hooguit {Limits.Story} tekens.", "story");
        }

        if (!Categories.All.Contains(input.Category))
        {
            return Problems.Refuse($"Kies een categorie: {string.Join(", ", Categories.All)}.", "category");
        }

        List<string> labels = Labels(input.Labels);
        if (labels.Count > Limits.Labels || labels.Any(l => l.Length > Limits.Label))
        {
            return Problems.Refuse($"Hooguit {Limits.Labels} labels van elk {Limits.Label} tekens.", "labels");
        }

        if (input.Servings is < 1 or > Limits.Servings)
        {
            return Problems.Refuse($"Een recept is voor 1 tot {Limits.Servings} personen.", "servings");
        }

        if (input.Minutes is < 1 or > Limits.Minutes)
        {
            return Problems.Refuse($"De tijd is 1 tot {Limits.Minutes} minuten, of leeg.", "minutes");
        }

        if (input.Lines.Count > Limits.Lines)
        {
            return Problems.Refuse($"Hooguit {Limits.Lines} ingrediënten en kruiden.", "lines");
        }

        if (input.Lines.Any(l => l.Amount is double amount && !(amount > 0 && amount <= Limits.Amount)))
        {
            return Problems.Refuse("Een hoeveelheid is meer dan nul, of leeg voor naar smaak.", "lines");
        }

        if (input.Lines.Any(l => l.Note.Trim().Length > Limits.Note))
        {
            return Problems.Refuse($"De toelichting bij een ingrediënt is hooguit {Limits.Note} tekens.", "lines");
        }

        List<int> ingredients = [.. input.Lines.Select(l => l.IngredientId).Distinct()];
        if (await db.Ingredients.CountAsync(i => ingredients.Contains(i.Id), ct) != ingredients.Count)
        {
            return Problems.Refuse("Een van de ingrediënten bestaat niet (meer).", "lines");
        }

        List<int> units = [.. input.Lines.Select(l => l.UnitId).OfType<int>().Distinct()];
        if (await db.Units.CountAsync(u => units.Contains(u.Id), ct) != units.Count)
        {
            return Problems.Refuse("Een van de eenheden bestaat niet (meer).", "lines");
        }

        List<int> tools = [.. (input.ToolIds ?? []).Distinct()];
        if (tools.Count > Limits.Tools)
        {
            return Problems.Refuse($"Hooguit {Limits.Tools} keukenspullen.", "toolIds");
        }

        if (await db.Tools.CountAsync(t => tools.Contains(t.Id), ct) != tools.Count)
        {
            return Problems.Refuse("Een van de keukenspullen bestaat niet (meer).", "toolIds");
        }

        if (input.Steps.Count > Limits.Steps)
        {
            return Problems.Refuse($"Hooguit {Limits.Steps} stappen.", "steps");
        }

        if (input.Steps.Any(s => string.IsNullOrWhiteSpace(s.Text) || s.Text.Length > Limits.StepText))
        {
            return Problems.Refuse($"Een stap heeft een tekst van hooguit {Limits.StepText} tekens.", "steps");
        }

        return input.Steps.Select(s => s.Photo).Append(input.Photo).Any(p => p is not null && photos.Find(p) is null)
            ? Problems.Refuse("Een foto bestaat niet (meer): upload hem opnieuw.", "photo")
            : null;
    }
}
