using System.Globalization;
using System.Text.RegularExpressions;

namespace Cv.Server.Blog;

/// <summary>Lines of a file on GitHub at one commit, as GitHub's "Copy permalink" gives them:
/// https://github.com/{owner}/{repository}/blob/{commit}/{path}#L12-L20. Pinned to a commit, the code never changes,
/// so the server fetches it once and keeps it.</summary>
public sealed partial record Permalink(string Owner, string Repository, string Commit, string Path, int? From, int? To)
{
    /// <summary>More lines than this is not a snippet: link to the file instead.</summary>
    public const int MaxLines = 400;

    public static Permalink? Parse(string text, out string? problem)
    {
        Match match = Pattern().Match(text.Trim());
        if (!match.Success)
        {
            problem = "een stukje code van GitHub is een link als https://github.com/eigenaar/repo/blob/commit/pad/bestand.cs#L12-L20.";
            return null;
        }

        string commit = match.Groups["commit"].Value;
        if (!Sha().IsMatch(commit))
        {
            problem = $"'{commit}' is geen commit. Een branch verandert nog: gebruik op GitHub 'Copy permalink' (of druk op y), dan staat de hele commit in de link.";
            return null;
        }

        int? from = Number(match.Groups["from"]);
        int? to = Number(match.Groups["to"]);
        if (from is null)
        {
            problem = "noem de regels: zet #L12-L20 achter de link (klik op GitHub op een regelnummer, en met shift op de laatste).";
            return null;
        }

        if (from < 1 || to < from || (to ?? from) - from >= MaxLines)
        {
            problem = $"de regels #L{from}-L{to} kloppen niet: de eerste is 1 of meer, de laatste niet kleiner, en het zijn er hoogstens {MaxLines}.";
            return null;
        }

        problem = null;
        return new(match.Groups["owner"].Value, match.Groups["repository"].Value, commit, match.Groups["path"].Value, from, to);
    }

    public int First => From ?? 1;

    public int Last => To ?? First;

    /// <summary>The page on GitHub, with the lines marked.</summary>
    public string Web => $"https://github.com/{Owner}/{Repository}/blob/{Commit}/{Path}" + (Last == First ? $"#L{First}" : $"#L{First}-L{Last}");

    /// <summary>The file itself.</summary>
    public string Raw => $"https://raw.githubusercontent.com/{Owner}/{Repository}/{Commit}/{Path}";

    public string FileName => Uri.UnescapeDataString(Path[(Path.LastIndexOf('/') + 1)..]);

    public string Label => Last == First ? $"{FileName}, regel {First}" : $"{FileName}, regels {First}–{Last}";

    /// <summary>The lines of this permalink from the whole file, without the indent they share.</summary>
    public string Cut(string file)
    {
        string[] lines = file.ReplaceLineEndings("\n").Split('\n');
        if (Last > lines.Length)
        {
            throw new InvalidDataException($"{FileName} heeft {lines.Length} regels, niet {Last}.");
        }

        string[] wanted = lines[(First - 1)..Last];
        int indent = wanted.Where(line => line.Trim().Length > 0).Select(line => line.Length - line.TrimStart(' ', '\t').Length).DefaultIfEmpty(0).Min();
        return string.Join("\n", wanted.Select(line => line.Length >= indent ? line[indent..] : line.TrimStart()));
    }

    private static int? Number(Group group) => group.Success ? int.Parse(group.Value, CultureInfo.InvariantCulture) : null;

    [GeneratedRegex(@"^https://github\.com/(?<owner>[A-Za-z0-9-]+)/(?<repository>[A-Za-z0-9._-]+)/blob/(?<commit>[^/]+)/(?<path>[^#?\s]+)(?:#L(?<from>\d{1,6})(?:-L(?<to>\d{1,6}))?)?$")]
    private static partial Regex Pattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex Sha();
}
