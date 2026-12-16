using System.Globalization;
using System.Text.RegularExpressions;
using Huisstijl.Services;

namespace Huisstijl.Tests;

/// <summary>Every site's accent together with the shared colours: readable in light and dark (WCAG AA, 4.5 to 1).</summary>
[TestClass]
public sealed partial class AccentTests
{
    private static readonly string[] Accent = ["primary", "primary-strong", "on-primary", "soft", "soft-ink"];

    private static readonly (string Text, string[] On)[] Pairs =
    [
        ("ink", ["base", "surface", "raised", "band"]), ("ink-muted", ["base", "surface", "raised", "band"]), ("ink-faint", ["base", "surface", "raised", "band"]),
        ("primary", ["base", "surface", "raised"]), ("on-primary", ["primary", "primary-strong"]), ("soft-ink", ["soft"]),
        ("danger", ["base", "surface", "danger-soft"]), ("ok", ["base", "surface", "ok-soft"]), ("warn", ["base", "surface", "warn-soft"]), ("ink", ["danger-soft", "ok-soft", "warn-soft"]),
    ];

    public static IEnumerable<object[]> SitesAndModes => SiteInfo.All.SelectMany(s => new object[][] { [s.Id, false], [s.Id, true] });

    [TestMethod]
    [DynamicData(nameof(SitesAndModes))]
    public void EveryTextIsReadable(string site, bool dark)
    {
        Dictionary<string, string> colors = Colors(site, dark);
        string[] tooFaint = [.. from pair in Pairs
                                from back in pair.On
                                let contrast = Contrast(colors[pair.Text], colors[back])
                                where contrast < 4.5
                                select string.Create(CultureInfo.InvariantCulture, $"{pair.Text} on {back}: {contrast:0.00}")];
        Assert.IsEmpty(tooFaint, string.Join(", ", tooFaint));
    }

    [TestMethod]
    [DynamicData(nameof(SitesAndModes))]
    public void AnAccentSetsItsFiveColoursAndNothingElse(string site, bool dark) =>
        CollectionAssert.AreEquivalent(Accent, Read($"{site}.css", dark).Keys.ToArray());

    private static Dictionary<string, string> Colors(string site, bool dark)
    {
        Dictionary<string, string> colors = Read("tokens.css", dark: false);
        foreach ((string name, string value) in (dark ? Read("tokens.css", dark) : []).Concat(Read($"{site}.css", dark)))
        {
            colors[name] = value;
        }

        return colors;
    }

    /// <summary>The colours of the rule for light or for dark.</summary>
    private static Dictionary<string, string> Read(string file, bool dark)
    {
        string css = Comment().Replace(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "css", file)), "");
        Dictionary<string, string> colors = [];
        foreach (Match rule in Rule().Matches(css).Where(r => r.Groups[1].Value.Contains("data-mode=dark", StringComparison.Ordinal) == dark))
        {
            foreach (Match color in Color().Matches(rule.Groups[2].Value))
            {
                colors[color.Groups[1].Value] = color.Groups[2].Value;
            }
        }

        return colors;
    }

    private static double Contrast(string a, string b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int at)
        {
            double v = int.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }

        return (.2126 * Channel(1)) + (.7152 * Channel(3)) + (.0722 * Channel(5));
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"([^{}]*)\{([^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"--th-([a-z-]+):\s*(#[0-9a-fA-F]{6})\b")]
    private static partial Regex Color();
}
