using System.Net;
using System.Net.Http.Json;
using Koken.Recipes.Api;

namespace Koken.Viewer.Services;

/// <summary>Reads the recipes, ingredients and units. The lists are kept while the app is open, so going back to
/// the search is instant; <see cref="Invalidate"/> after a change.</summary>
public sealed class RecipeService(HttpClient http)
{
    private Task<List<RecipeSummaryDto>>? recipes;
    private Task<List<IngredientDto>>? ingredients;
    private Task<List<UnitDto>>? units;

    public async Task<IReadOnlyList<RecipeSummaryDto>> RecipesAsync()
    {
        // A failed load is not kept: the next page tries again.
        if (recipes is null or { IsFaulted: true } or { IsCanceled: true })
        {
            recipes = Load();
        }

        return await recipes;

        async Task<List<RecipeSummaryDto>> Load() => await http.GetFromJsonAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto) ?? [];
    }

    public async Task<IReadOnlyList<IngredientDto>> IngredientsAsync()
    {
        if (ingredients is null or { IsFaulted: true } or { IsCanceled: true })
        {
            ingredients = Load();
        }

        return await ingredients;

        async Task<List<IngredientDto>> Load() => await http.GetFromJsonAsync(ApiRoutes.Ingredients.Base, ApiJson.Default.ListIngredientDto) ?? [];
    }

    public async Task<IReadOnlyList<UnitDto>> UnitsAsync()
    {
        if (units is null or { IsFaulted: true } or { IsCanceled: true })
        {
            units = Load();
        }

        return await units;

        async Task<List<UnitDto>> Load() => await http.GetFromJsonAsync(ApiRoutes.Units.Base, ApiJson.Default.ListUnitDto) ?? [];
    }

    /// <summary>A whole recipe, always fresh; null when there is none at that address.</summary>
    public async Task<RecipeDto?> RecipeAsync(string slug)
    {
        using HttpResponseMessage response = await http.GetAsync(ApiRoutes.Recipes.For(slug));
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(ApiJson.Default.RecipeDto);
    }

    public void Invalidate() => (recipes, ingredients, units) = (null, null, null);
}
