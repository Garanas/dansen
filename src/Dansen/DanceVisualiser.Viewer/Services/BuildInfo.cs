using System.Globalization;

namespace DanceVisualiser.Viewer.Services;

/// <summary>
/// Which build is running, for the footer: <see cref="Commit"/> and <see cref="TimeUtc"/> are
/// written into BuildInfo.g.cs by the GenerateBuildInfo target of the project file.
/// </summary>
public static partial class BuildInfo
{
    public const string Repository = "https://github.com/Garanas/jipwijnia-websites";

    /// <summary>The first 7 characters of the commit, or null when the build did not know it.</summary>
    public static string? ShortCommit => Commit.Length >= 7 ? Commit[..7] : null;

    /// <summary>The commit on GitHub, or the repository when the commit is unknown.</summary>
    public static string Link => Commit.Length > 0 ? $"{Repository}/commit/{Commit}" : Repository;

    /// <summary>The moment of the build in the visitor's own time zone, in Dutch.</summary>
    public static string Time
    {
        get
        {
            if (!DateTime.TryParse(TimeUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime utc))
            {
                return "";
            }
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local);
            return $"Gebouwd op {Dutch.LongDate(DateOnly.FromDateTime(local))} om {local:HH:mm}";
        }
    }
}
