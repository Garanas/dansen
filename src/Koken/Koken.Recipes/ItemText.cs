using System.Globalization;
using System.Text.RegularExpressions;
using Koken.Recipes.Api;
using Sites.Api;

namespace Koken.Recipes;

/// <summary>Something typed on the shopping list, understood as far as possible.</summary>
/// <param name="Ingredient">The ingredient it is, so it adds up with the recipes; null for "batterijen".</param>
/// <param name="Name">What it is called on the list.</param>
public sealed partial record ItemText(IngredientDto? Ingredient, string Name, double? Amount, UnitDto? Unit)
{
    /// <summary>Reads "2 l melk", "500g bloem", "1½ ui", "1/2 citroen" or "wc-papier". Without a known unit the
    /// number counts pieces; text it does not understand stays as it was typed.</summary>
    public static ItemText Read(string text, IReadOnlyCollection<IngredientDto> ingredients, IReadOnlyCollection<UnitDto> units)
    {
        string name = text.Trim();
        double? amount = null;
        UnitDto? unit = null;
        if (NumberPattern().Match(name) is { Success: true } match && ReadNumber(match) is double number)
        {
            string rest = name[match.Length..];
            string[] words = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            unit = words.Length == 2 ? units.FirstOrDefault(u => Is(u.Name, words[0]) || Is(u.Plural, words[0])) : null;
            // "7up" is a drink, "500g bloem" an amount: without a space the number needs a unit behind it.
            if (unit is not null)
            {
                (amount, name) = (number, words[1]);
            }
            else if (rest.Length > 0 && char.IsWhiteSpace(rest[0]))
            {
                (amount, name) = (number, rest.Trim());
            }
        }

        IngredientDto? ingredient = ingredients.FirstOrDefault(i => Is(i.Name, name) || Is(i.Plural, name));
        return new ItemText(ingredient, ingredient?.Name ?? name, amount, unit);
    }

    /// <summary>An amount on its own, as typed in the recipe form: "2", "1,5", "½", "1½", "1/2"; null when it is not one.</summary>
    public static double? ReadAmount(string text) =>
        NumberPattern().Match(text.Trim()) is { Success: true } match && match.Length == text.Trim().Length ? ReadNumber(match) : null;

    /// <summary>An amount as <see cref="ReadAmount"/> reads it back, not rounded as <see cref="Amounts"/> shows it:
    /// saving a recipe again must not change it. A third is "1/3", not sixteen decimals.</summary>
    public static string WriteAmount(double amount)
    {
        string text = amount.ToString("0.#########", CultureInfo.InvariantCulture);
        if (text.Length - text.IndexOf('.') > 5 && text.Contains('.'))
        {
            for (int below = 3; below <= 16; below++)
            {
                double whole = Math.Round(amount * below);
                if (whole / below == amount)
                {
                    return string.Create(CultureInfo.InvariantCulture, $"{whole:0}/{below}");
                }
            }
        }

        return text.Replace('.', ',');
    }

    private static bool Is(string name, string typed) => PlainText.Fold(name) == PlainText.Fold(typed);

    private static double? ReadNumber(Match match)
    {
        double value = 0;
        if (match.Groups["whole"] is { Success: true } whole)
        {
            value = double.Parse(whole.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }

        if (match.Groups["below"] is { Success: true } below)
        {
            value /= double.Parse(below.Value, CultureInfo.InvariantCulture);
        }

        value += match.Groups["part"].Value switch { "¼" => 0.25, "½" => 0.5, "¾" => 0.75, _ => 0 };
        return value is > 0 and <= Limits.Amount ? value : null;
    }

    [GeneratedRegex(@"^(?:(?<whole>[0-9]{1,9}(?:[.,][0-9]{1,9})?)(?:/(?<below>[0-9]{1,3}))?(?:\s?(?<part>[¼½¾]))?|(?<part>[¼½¾]))")]
    private static partial Regex NumberPattern();
}
