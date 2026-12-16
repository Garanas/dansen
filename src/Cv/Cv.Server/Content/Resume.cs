using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Cv.Server.Content;

/// <summary>Everything on the cv, from Content/cv.yaml. Read once, when the server starts.</summary>
public sealed partial class Resume
{
    public Profile Profile { get; set; } = new();
    public List<ResumeItem> Work { get; set; } = [];
    public List<ResumeItem> Projects { get; set; } = [];
    public List<ResumeItem> Education { get; set; } = [];
    public List<ResumeItem> Certificates { get; set; } = [];
    public List<ResumeItem> Skills { get; set; } = [];

    /// <summary>Reads and checks the file. Throws with every problem listed, in Dutch: the owner of the cv reads them.</summary>
    /// <param name="showDrafts">Keep the items marked <c>draft</c>; only on the owner's own computer.</param>
    public static Resume Load(string yaml, bool showDrafts)
    {
        Resume resume;
        try
        {
            // A key it does not know is an error: a typing mistake would otherwise drop a line from the cv unnoticed.
            resume = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build()
                .Deserialize<Resume?>(yaml) ?? new Resume();
        }
        catch (YamlException e)
        {
            throw new InvalidDataException($"cv.yaml, regel {e.Start.Line}: {(e.InnerException ?? e).Message}", e);
        }

        List<string> problems = [];
        resume.Profile ??= new Profile();
        resume.Profile.Check(problems);
        resume.Work = Prepare(resume.Work, "work");
        resume.Projects = Prepare(resume.Projects, "projects");
        resume.Education = Prepare(resume.Education, "education");
        resume.Certificates = Prepare(resume.Certificates, "certificates");
        resume.Skills = Prepare(resume.Skills, "skills", sort: false);
        return problems.Count == 0 ? resume : throw new InvalidDataException("cv.yaml klopt niet:\n- " + string.Join("\n- ", problems));

        List<ResumeItem> Prepare(List<ResumeItem>? items, string block, bool sort = true)
        {
            items ??= [];
            for (int i = 0; i < items.Count; i++)
            {
                items[i] ??= new ResumeItem();
                items[i].Check($"{block}, item {i + 1}", problems);
            }

            IEnumerable<ResumeItem> shown = items.Where(item => showDrafts || !item.Draft);
            // Newest first: what still runs, then by the last month.
            return sort
                ? [.. shown.OrderByDescending(item => item.To ?? "9999", StringComparer.Ordinal).ThenByDescending(item => item.From, StringComparer.Ordinal)]
                : [.. shown];
        }
    }

    internal static bool IsHttps(string address) => Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps;

    [GeneratedRegex("^(19|20)[0-9]{2}-(0[1-9]|1[0-2])$")]
    internal static partial Regex Month();
}

/// <summary>The head of the cv.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Intro { get; set; } = "";

    /// <summary>For search engines and link previews.</summary>
    public string Description { get; set; } = "";
    public List<string> Facts { get; set; } = [];
    public string Email { get; set; } = "";
    public string? Github { get; set; }

    /// <summary>What work is welcome now, at the head of the line of jobs; null for nothing.</summary>
    public Availability? Availability { get; set; }

    /// <summary>A file in wwwroot/images; null for a cv without a photo.</summary>
    public string? Photo { get; set; }

    internal void Check(List<string> problems)
    {
        Facts ??= [];
        foreach ((string name, string? value) in new[] { ("name", Name), ("headline", Headline), ("intro", Intro), ("description", Description), ("email", Email) })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add($"profile: {name} ontbreekt.");
            }
        }

        if (Github is not null && !Resume.IsHttps(Github))
        {
            problems.Add("profile: github moet met https:// beginnen.");
        }

        if (Availability is not null && (string.IsNullOrWhiteSpace(Availability.Title) || string.IsNullOrWhiteSpace(Availability.Text)))
        {
            problems.Add("profile: availability heeft een title en een text nodig.");
        }
    }
}

/// <summary>The sign at the head of the line of jobs: the work that is welcome, and on what terms.</summary>
public sealed class Availability
{
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>One job, project, school, certificate or group of skills.</summary>
public sealed class ResumeItem
{
    public string Title { get; set; } = "";
    public string? Organisation { get; set; }
    public string? Place { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }

    /// <summary>Earlier periods in the same job; they only show, the order follows <see cref="From"/> and <see cref="To"/>.</summary>
    public List<Period> Earlier { get; set; } = [];
    public string? Text { get; set; }
    public List<string> Points { get; set; } = [];
    public List<string> Tags { get; set; } = [];
    public string? Link { get; set; }
    public bool Draft { get; set; }

    /// <summary>"mrt 2022 – heden", "mei 2024", or empty without a date. Every period in <see cref="Earlier"/> follows after a comma.</summary>
    public string When => string.Join(", ", Earlier.Prepend(new Period { From = From, To = To }).Select(period => period.ToString()).Where(text => text.Length > 0));

    public string Where => string.Join(", ", new[] { Organisation, Place }.Where(part => !string.IsNullOrWhiteSpace(part)));

    internal void Check(string where, List<string> problems)
    {
        Earlier ??= [];
        Points ??= [];
        Tags ??= [];
        if (string.IsNullOrWhiteSpace(Title))
        {
            problems.Add($"{where}: title ontbreekt.");
        }
        else
        {
            where += $" ({Title})";
        }

        Period.Check(From, To, where, problems);
        foreach (Period? period in Earlier)
        {
            if (period?.From is null || period.To is null)
            {
                problems.Add($"{where}: een periode in earlier heeft een from en een to nodig.");
            }

            Period.Check(period?.From, period?.To, $"{where}, earlier", problems);
        }

        if (Link is not null && !Resume.IsHttps(Link))
        {
            problems.Add($"{where}: link moet met https:// beginnen.");
        }
    }
}

/// <summary>From one month up to and including another, both as 2024-09; without <see cref="To"/> it still runs.</summary>
public sealed class Period
{
    private static readonly string[] Months = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

    public string? From { get; set; }
    public string? To { get; set; }

    public override string ToString() => From is null ? "" : From == To ? Name(From) : $"{Name(From)} – {(To is null ? "heden" : Name(To))}";

    internal static void Check(string? from, string? to, string where, List<string> problems)
    {
        bool dates = true;
        foreach ((string name, string? month) in new[] { ("from", from), ("to", to) })
        {
            if (month is not null && !Resume.Month().IsMatch(month))
            {
                problems.Add($"{where}: {name} is '{month}', maar moet een jaar en maand zijn, zoals 2024-09.");
                dates = false;
            }
        }

        if (dates && to is not null && (from is null || string.CompareOrdinal(to, from) < 0))
        {
            problems.Add($"{where}: to ligt voor from, of from ontbreekt.");
        }
    }

    private static string Name(string month) => $"{Months[int.Parse(month.AsSpan(5), CultureInfo.InvariantCulture) - 1]} {month[..4]}";
}
