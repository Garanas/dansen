using System.Text.Json;
using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace Koken.Server;

/// <summary>What every page of Koken is about, for search engines and link previews: a recipe comes with its
/// photo, and as a schema.org Recipe.</summary>
internal static class KokenPages
{
    private const string Description = "Mijn recepten: zoek op wat je in huis hebt en reken om naar het aantal eters.";

    public static async Task<PageHead> ForAsync(string path, KokenDb db, CancellationToken ct)
    {
        switch (SitePages.Parts(path))
        {
            case []:
                return new PageHead("Kokkerellen", Description, Data: (json, site) =>
                {
                    json.WriteString("@type", "WebSite");
                    json.WriteString("name", "Kokkerellen");
                    json.WriteString("url", site);
                    json.WriteString("description", Description);
                    json.WriteString("inLanguage", "nl-NL");
                });
            case ["recepten", string slug]:
                Recipe? found = await RecipeEndpoints.Whole(db).AsNoTracking().FirstOrDefaultAsync(r => r.Slug == slug, ct);
                if (found is null)
                {
                    return Missing;
                }

                RecipeDto recipe = found.ToDto();
                string about = PageHead.Short(recipe.Intro.Length > 0 ? recipe.Intro : recipe.Story.Length > 0 ? recipe.Story
                    : $"Met {string.Join(", ", recipe.Lines.Select(l => l.Ingredient.Plural).Distinct())}.");
                return new PageHead($"{recipe.Title} · Kokkerellen", about, recipe.Photo, Article: true, Data: (json, site) => Write(json, site, recipe, about));
            case ["lijst"] or ["lijst", "delen"]:
                return new PageHead("Boodschappen · Kokkerellen", "Je boodschappenlijst, op je eigen telefoon en ook zonder bereik.", Index: false);
            case ["lijst", "ontvangen"]:
                return new PageHead("Gedeelde boodschappenlijst · Kokkerellen", "Open de link om de lijst op je eigen telefoon te zetten.", Index: false);
            case ["beheer"] or ["beheer", "ingredienten" or "kruiden" or "keukenspullen" or "eenheden"] or ["beheer", "recepten", _]:
                return new PageHead("Beheer · Kokkerellen", Description, Index: false);
            default:
                return Missing;
        }
    }

    public static void MapSearchFiles(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.Robots, (HttpContext context) => SitePages.Robots(context, ApiRoutes.Sitemap, "/beheer"));
        app.MapGet(ApiRoutes.Sitemap, async (HttpContext context, KokenDb db, CancellationToken ct) =>
        {
            List<string> slugs = await db.Recipes.OrderBy(r => r.Slug).Select(r => r.Slug).ToListAsync(ct);
            return SitePages.Sitemap(context, slugs.Select(s => ($"recepten/{Uri.EscapeDataString(s)}", (DateOnly?)null)).Prepend(("", null)));
        });
    }

    private static PageHead Missing => new("Niet gevonden · Kokkerellen", Description, Index: false, Found: false);

    private static void Write(Utf8JsonWriter json, string site, RecipeDto recipe, string about)
    {
        json.WriteString("@type", "Recipe");
        json.WriteString("name", recipe.Title);
        json.WriteString("description", about);
        json.WriteString("inLanguage", "nl-NL");
        json.WriteString("recipeCategory", recipe.Category);
        json.WriteString("recipeYield", recipe.Servings == 1 ? "1 persoon" : $"{recipe.Servings} personen");
        if (recipe.Minutes is int minutes)
        {
            json.WriteString("totalTime", $"PT{minutes}M");
        }

        if (recipe.Labels.Count > 0)
        {
            json.WriteString("keywords", string.Join(", ", recipe.Labels));
        }

        if (recipe.Photo is not null)
        {
            json.WriteString("image", PageHead.PhotoAddress(site, recipe.Photo));
        }

        json.WriteStartArray("recipeIngredient");
        foreach (RecipeLineDto line in recipe.Lines)
        {
            string name = $"{Amounts.Text(line.Amount, line.Unit)} {Amounts.Name(line.Ingredient.Name, line.Ingredient.Plural, line.Amount, line.Unit)}".Trim();
            json.WriteStringValue(line.Note.Length > 0 ? $"{name}, {line.Note}" : name);
        }

        json.WriteEndArray();
        if (recipe.Tools.Count > 0)
        {
            json.WriteStartArray("tool");
            foreach (ToolDto tool in recipe.Tools)
            {
                json.WriteStringValue(tool.Name);
            }

            json.WriteEndArray();
        }

        json.WriteStartArray("recipeInstructions");
        foreach (RecipeStepDto step in recipe.Steps)
        {
            json.WriteStartObject();
            json.WriteString("@type", "HowToStep");
            json.WriteString("text", $"{(step.Tip ? "Tip: " : "")}{(step.Optional ? "Optioneel: " : "")}{step.Text}");
            if (step.Photo is not null)
            {
                json.WriteString("image", PageHead.PhotoAddress(site, step.Photo));
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
