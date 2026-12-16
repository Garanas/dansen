namespace Koken.Viewer.Services;

/// <summary>Small Dutch phrases used on more than one page.</summary>
public static class Dutch
{
    public static string People(int servings) => servings == 1 ? "1 persoon" : $"{servings} personen";

    public static string Recipes(int count) => count == 1 ? "1 recept" : $"{count} recepten";

    public static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>"a", "a en b", "a, b en c".</summary>
    public static string And(IReadOnlyList<string> words) =>
        words.Count < 2 ? string.Concat(words) : $"{string.Join(", ", words.SkipLast(1))} en {words[^1]}";
}
