using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Koken.Recipes.Api;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace Koken.Viewer.Services;

/// <summary>Reads the recipes, ingredients, units and tools. The lists are kept while the app is open, so going back to
/// the search is instant; <see cref="Invalidate"/> after a change.</summary>
public sealed class RecipeService(HttpClient http)
{
    private Task<List<RecipeSummaryDto>>? recipes;
    private Task<List<IngredientDto>>? ingredients;
    private Task<List<UnitDto>>? units;
    private Task<List<ToolDto>>? tools;

    /// <param name="fresh">For Beheer: from the server itself, never from a copy on the device. A form filled from an
    /// old copy would put the old text back when it is saved.</param>
    public async Task<IReadOnlyList<RecipeSummaryDto>> RecipesAsync(bool fresh = false) =>
        await (recipes = Keep(recipes, fresh) ?? LoadAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto, fresh));

    /// <inheritdoc cref="RecipesAsync"/>
    public async Task<IReadOnlyList<IngredientDto>> IngredientsAsync(bool fresh = false) =>
        await (ingredients = Keep(ingredients, fresh) ?? LoadAsync(ApiRoutes.Ingredients.Base, ApiJson.Default.ListIngredientDto, fresh));

    /// <inheritdoc cref="RecipesAsync"/>
    public async Task<IReadOnlyList<UnitDto>> UnitsAsync(bool fresh = false) =>
        await (units = Keep(units, fresh) ?? LoadAsync(ApiRoutes.Units.Base, ApiJson.Default.ListUnitDto, fresh));

    /// <inheritdoc cref="RecipesAsync"/>
    public async Task<IReadOnlyList<ToolDto>> ToolsAsync(bool fresh = false) =>
        await (tools = Keep(tools, fresh) ?? LoadAsync(ApiRoutes.Tools.Base, ApiJson.Default.ListToolDto, fresh));

    /// <summary>A whole recipe; null when there is none at that address.</summary>
    /// <inheritdoc cref="RecipesAsync"/>
    public async Task<RecipeDto?> RecipeAsync(string slug, bool fresh = false)
    {
        using HttpResponseMessage response = await GetAsync(ApiRoutes.Recipes.For(slug), fresh);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(ApiJson.Default.RecipeDto);
    }

    public void Invalidate() => (recipes, ingredients, units, tools) = (null, null, null, null);

    /// <summary>A failed load is not kept: the next page tries again.</summary>
    private static Task<T>? Keep<T>(Task<T>? loaded, bool fresh) => fresh || loaded is { IsFaulted: true } or { IsCanceled: true } ? null : loaded;

    private async Task<List<T>> LoadAsync<T>(string path, JsonTypeInfo<List<T>> type, bool fresh)
    {
        using HttpResponseMessage response = await GetAsync(path, fresh);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(type) ?? [];
    }

    private async Task<HttpResponseMessage> GetAsync(string path, bool fresh)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        if (fresh)
        {
            request.SetBrowserRequestCache(BrowserRequestCache.NoStore);
        }

        return await http.SendAsync(request);
    }
}
