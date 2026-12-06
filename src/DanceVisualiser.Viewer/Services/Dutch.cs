namespace DanceVisualiser.Viewer.Services;

/// <summary>Dutch text without culture data in the browser (the app runs with invariant globalization).</summary>
public static class Dutch
{
    private static readonly string[] Months = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
    private static readonly string[] Days = ["zo", "ma", "di", "wo", "do", "vr", "za"];
    private static readonly string[] FullMonths = ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];
    private static readonly string[] FullDays = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];

    /// <summary>"do 19 nov".</summary>
    public static string Date(DateOnly date) => $"{Days[(int)date.DayOfWeek]} {date.Day} {Months[date.Month - 1]}";

    /// <summary>"5 december".</summary>
    public static string DayMonth(DateOnly date) => $"{date.Day} {FullMonths[date.Month - 1]}";

    /// <summary>"zaterdag 5 december 2026".</summary>
    public static string LongDate(DateOnly date) => $"{FullDays[(int)date.DayOfWeek]} {date.Day} {FullMonths[date.Month - 1]} {date.Year}";

    /// <summary>"December 2026".</summary>
    public static string Month(DateOnly date) => $"{char.ToUpperInvariant(FullMonths[date.Month - 1][0])}{FullMonths[date.Month - 1][1..]} {date.Year}";

    /// <summary>The kind of a diary entry, as a label: "Feest", "Les".</summary>
    public static string Kind(string kind) => kind switch
    {
        "feest" => "Feest",
        "workshop" => "Workshop",
        "oefenen" => "Oefenen",
        "les" => "Les",
        _ => "Moment",
    };

    /// <summary>The kinds as a filter: "Feesten", "Lessen".</summary>
    public static string Kinds(string kind) => kind switch
    {
        "feest" => "Feesten",
        "workshop" => "Workshops",
        "oefenen" => "Oefenen",
        "les" => "Lessen",
        _ => "Overig",
    };

    public static string Count(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count} {many}";

    public static string Tips(int count) => count == 1 ? "1 tip" : $"{count} tips";

    public static string Level(string level) => level switch
    {
        "beginner" => "Beginner",
        "gemiddeld" => "Gemiddeld",
        "gevorderd" => "Gevorderd",
        _ => level,
    };

    public static string Role(string role) => role switch
    {
        "leider" => "Leider",
        "volger" => "Volger",
        _ => "Beide",
    };
}
