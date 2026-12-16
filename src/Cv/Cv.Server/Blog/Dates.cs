namespace Cv.Server.Blog;

/// <summary>Dates in Dutch: the server runs without culture data (InvariantGlobalization).</summary>
public static class Dates
{
    private static readonly string[] Months =
        ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>16 december 2026.</summary>
    public static string Dutch(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {date.Year}";

    /// <summary>2026-12-16, for a time element and for search engines.</summary>
    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
