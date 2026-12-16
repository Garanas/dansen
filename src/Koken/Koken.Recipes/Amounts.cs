using System.Globalization;
using Koken.Recipes.Api;

namespace Koken.Recipes;

/// <summary>Amounts as a cook reads them: "1½", "600 g", "1,2 kg", "2 tenen".</summary>
public static class Amounts
{
    /// <summary>The units written as a number of grams or millilitres. The others that convert, a spoon or a
    /// cup, stay what they are: nobody weighs "15 ml olijfolie".</summary>
    private static readonly HashSet<string> Metric = ["mg", "g", "kg", "ml", "cl", "dl", "l"];

    /// <summary>An amount for another number of people.</summary>
    public static double? Scale(double? amount, int servings, int writtenFor) => amount * servings / writtenFor;

    /// <summary>The amount with its unit; empty for "to taste".</summary>
    /// <param name="shop">On the shopping list: what is counted goes up to a whole, since nobody sells half an onion.</param>
    public static string Text(double? amount, UnitDto? unit, bool shop = false)
    {
        if (amount is not double value)
        {
            return "";
        }

        if (unit is { Factor: double factor } && Metric.Contains(unit.Name))
        {
            return MetricText(value * factor, unit.Kind);
        }

        double shown = Rounded(value, unit, shop);
        string number = Quarters(shown);
        return unit is null ? number : $"{number} {(shown > 1 ? unit.Plural : unit.Name)}";
    }

    /// <summary>The ingredient's name beside that amount: "1 ui", "1½ uien", "600 g aardappelen".</summary>
    public static string Name(string name, string plural, double? amount, UnitDto? unit, bool shop = false) =>
        unit is null && amount is double value && Rounded(value, null, shop) <= 1 ? name : plural;

    /// <summary>Grams or millilitres: whole ones, fives from 50, and kilos or litres from 1000.</summary>
    internal static string MetricText(double value, string kind)
    {
        (string small, string large) = kind == UnitKinds.Weight ? ("g", "kg") : ("ml", "l");
        double rounded = value >= 1000 ? value
            : value >= 50 ? Round(value / 5) * 5
            : value >= 1 ? Round(value)
            : value;
        return rounded >= 1000 ? $"{Number(rounded / 1000)} {large}" : $"{Number(rounded)} {small}";
    }

    /// <summary>Quarters, at least one; in the shop whole ones, rounded up.</summary>
    private static double Rounded(double value, UnitDto? unit, bool shop) =>
        shop && unit?.Factor is null ? Math.Ceiling(value - 1e-6) : Math.Max(1, Round(value * 4)) / 4;

    private static string Quarters(double value)
    {
        double whole = Math.Floor(value);
        string part = (value - whole) switch { 0.25 => "¼", 0.5 => "½", 0.75 => "¾", _ => "" };
        return whole == 0 && part.Length > 0 ? part : whole.ToString("0", CultureInfo.InvariantCulture) + part;
    }

    private static double Round(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>At most two decimals, with the Dutch comma (the app runs with invariant globalization).</summary>
    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
}
