using System.Text.RegularExpressions;
using Koken.Recipes.Api;
using Sites.Api;

namespace Koken.Recipes;

/// <summary>A recipe that was found.</summary>
/// <param name="Through">The ingredients (plural) that matched, to show why it is there.</param>
public sealed record RecipeHit(RecipeSummaryDto Recipe, IReadOnlyList<string> Through);

/// <summary>Searches the whole list in the browser. Every word has to fit the recipe: an ingredient, its title,
/// its category or a label. A question works too: "wat kan ik maken met aardappelen en ei?".</summary>
public static partial class RecipeSearch
{
    /// <summary>The words of a question that say nothing about the recipe.</summary>
    private static readonly HashSet<string> Ignored =
        ["wat", "kan", "ik", "maken", "met", "en", "een", "de", "het", "of", "iets", "recept", "recepten", "van", "voor"];

    /// <param name="category">Only this category, or null for all.</param>
    /// <param name="labels">A recipe has to carry every one of them.</param>
    public static IReadOnlyList<RecipeHit> Find(IEnumerable<RecipeSummaryDto> recipes, string query, string? category = null, IReadOnlyCollection<string>? labels = null)
    {
        string[] words = [.. Separators().Split(PlainText.Fold(query)).Where(w => w.Length > 0 && !Ignored.Contains(w))];
        List<RecipeHit> hits = [];
        foreach (RecipeSummaryDto recipe in recipes)
        {
            if ((category is null || recipe.Category == category) && (labels ?? []).All(recipe.Labels.Contains)
                && Match(recipe, words) is { } through)
            {
                hits.Add(new RecipeHit(recipe, through));
            }
        }

        return hits;
    }

    /// <summary>The ingredients the words matched, or null when a word fits nothing.</summary>
    private static List<string>? Match(RecipeSummaryDto recipe, string[] words)
    {
        List<string> through = [];
        foreach (string word in words)
        {
            IngredientNameDto? ingredient = recipe.Ingredients.FirstOrDefault(i => Starts(i.Name, word) || Starts(i.Plural, word)
                // "aardappels" as well, where the plural is kept as "aardappelen".
                || PlainText.Fold(i.Name) + "s" == word);
            if (ingredient is not null)
            {
                if (!through.Contains(ingredient.Plural))
                {
                    through.Add(ingredient.Plural);
                }
            }
            else if (!FitsTitle(recipe, word))
            {
                return null;
            }
        }

        return through;
    }

    /// <summary>A short word ("ei", "ui") only counts at the start of a word of the title, else it is in half of them.</summary>
    private static bool FitsTitle(RecipeSummaryDto recipe, string word) => word.Length < 3
        ? Starts(recipe.Title, word)
        : PlainText.Fold(recipe.Title).Contains(word, StringComparison.Ordinal)
            || recipe.Category == word
            || recipe.Labels.Any(l => PlainText.Fold(l).StartsWith(word, StringComparison.Ordinal));

    /// <summary>Whether one of the words of <paramref name="text"/> starts with <paramref name="word"/>.</summary>
    private static bool Starts(string text, string word) =>
        Separators().Split(PlainText.Fold(text)).Any(part => part.StartsWith(word, StringComparison.Ordinal));

    [GeneratedRegex(@"[^\p{L}\p{Nd}]+")]
    private static partial Regex Separators();
}
