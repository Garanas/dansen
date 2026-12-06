namespace DanceVisualiser.Viewer.Services;

/// <summary>Dutch text without culture data in the browser (the app runs with invariant globalization).</summary>
public static class Dutch
{
    private static readonly string[] Months = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
    private static readonly string[] Days = ["zo", "ma", "di", "wo", "do", "vr", "za"];

    /// <summary>"do 19 nov".</summary>
    public static string Date(DateOnly date) => $"{Days[(int)date.DayOfWeek]} {date.Day} {Months[date.Month - 1]}";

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
