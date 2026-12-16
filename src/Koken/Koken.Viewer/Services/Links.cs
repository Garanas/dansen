using Koken.Recipes.Api;

namespace Koken.Viewer.Services;

/// <summary>The addresses of the app's own pages and of the photos, relative to the site.</summary>
public static class Links
{
    public const string Admin = "beheer";
    public const string AdminIngredients = "beheer/ingredienten";
    public const string NewRecipe = "beheer/recepten/nieuw";

    public static string Recipe(string slug) => $"recepten/{Uri.EscapeDataString(slug)}";

    public static string EditRecipe(int id) => $"beheer/recepten/{id}";

    /// <summary>The recipes with one label.</summary>
    public static string Label(string label) => $"?label={Uri.EscapeDataString(label)}";

    public static string Photo(string name) => ApiRoutes.Photos.For(name).TrimStart('/');

    public static string SmallPhoto(string name) => ApiRoutes.Photos.SmallFor(name).TrimStart('/');
}
