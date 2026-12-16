namespace Koken.Viewer.Services;

/// <summary>Small Dutch phrases used on more than one page.</summary>
public static class Dutch
{
    public static string People(int servings) => servings == 1 ? "1 persoon" : $"{servings} personen";

    public static string Recipes(int count) => count == 1 ? "1 recept" : $"{count} recepten";

    public static string Things(int count) => count == 1 ? "1 ding" : $"{count} dingen";

    private static readonly string[] Days = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];

    private static readonly string[] Months =
        ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>"vandaag", "morgen", "vrijdag 18 december".</summary>
    public static string Day(DateOnly day, DateOnly today) => (day.DayNumber - today.DayNumber) switch
    {
        0 => "vandaag",
        1 => "morgen",
        _ => $"{Days[(int)day.DayOfWeek]} {day.Day} {Months[day.Month - 1]}",
    };

    public static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>"a", "a en b", "a, b en c".</summary>
    public static string And(IReadOnlyList<string> words) =>
        words.Count < 2 ? string.Concat(words) : $"{string.Join(", ", words.SkipLast(1))} en {words[^1]}";
}
