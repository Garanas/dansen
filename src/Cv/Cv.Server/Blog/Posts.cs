using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.Tables;
using Markdig.Extensions.Yaml;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Sites.Ui.Components;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Cv.Server.Blog;

/// <summary>A post: Content/blog/{Slug}.md, its front matter and its Markdown.</summary>
/// <param name="Chapters">Its ## headings, for the table of contents.</param>
/// <param name="Snippets">The code on GitHub it shows.</param>
public sealed record Post(
    string Slug, string Title, DateOnly Date, string Summary, bool Draft, DateOnly? Updated, string Markdown,
    IReadOnlyList<TocItem> Chapters, IReadOnlyList<Permalink> Snippets, int Minutes)
{
    public string Path => $"blog/{Slug}";
}

/// <summary>Every post, newest first: read and checked once at the start. A mistake in a post stops the server
/// there, with every problem and its line, as cv.yaml does. Drafts are left out unless they are shown.</summary>
public sealed partial class Posts
{
    private static readonly string[] Keys = ["title", "date", "summary", "draft", "updated"];

    /// <summary>Ids the layout uses itself; a heading may not take them.</summary>
    private static readonly string[] Taken = ["inhoud"];

    private readonly Snippets snippets;
    private readonly ConcurrentDictionary<string, (int Version, string Html)> rendered = new();

    private Posts(IReadOnlyList<Post> all, Snippets snippets)
    {
        All = all;
        this.snippets = snippets;
    }

    public IReadOnlyList<Post> All { get; }

    public Post? Find(string slug) => All.FirstOrDefault(post => post.Slug == slug);

    /// <summary>The post before (older) and after (newer) this one.</summary>
    public (Post? Older, Post? Newer) Around(Post post)
    {
        int at = All.ToList().IndexOf(post);
        return (at + 1 < All.Count ? All[at + 1] : null, at > 0 ? All[at - 1] : null);
    }

    /// <summary>The post as HTML, with the code fetched so far. Rendered again once more code has arrived.</summary>
    public string Html(Post post)
    {
        int version = snippets.Version;
        if (rendered.TryGetValue(post.Slug, out var known) && known.Version == version)
        {
            return known.Html;
        }

        string html = Render(post.Markdown, snippets);
        rendered[post.Slug] = (version, html);
        return html;
    }

    public static Posts Load(string folder, bool showDrafts, Snippets snippets)
    {
        List<string> problems = [];
        List<Post> posts = [];
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.md") : [];
        foreach (string file in files.Order(StringComparer.Ordinal))
        {
            Post? post = Read(System.IO.Path.GetFileNameWithoutExtension(file), File.ReadAllText(file), problems);
            if (post is not null && (showDrafts || !post.Draft))
            {
                posts.Add(post);
            }
        }

        return problems.Count == 0
            ? new([.. posts.OrderByDescending(post => post.Date).ThenBy(post => post.Slug, StringComparer.Ordinal)], snippets)
            : throw new InvalidDataException("De blog klopt niet:\n- " + string.Join("\n- ", problems));
    }

    /// <summary>One post, or null with its problems added (each starting with the file and the line).</summary>
    internal static Post? Read(string slug, string text, List<string> problems)
    {
        int before = problems.Count;
        string file = $"blog/{slug}.md";
        void Problem(int line, string what) => problems.Add(line > 0 ? $"{file}, regel {line}: {what}" : $"{file}: {what}");

        if (!Slug().IsMatch(slug))
        {
            Problem(0, "de naam van het bestand is het adres van de post: kleine letters, cijfers en streepjes, zoals mijn-eerste-post.md.");
        }

        MarkdownDocument document = Markdown.Parse(text, Pipeline);
        YamlFrontMatterBlock? front = document.Descendants<YamlFrontMatterBlock>().FirstOrDefault();
        if (front is null)
        {
            Problem(1, "een post begint met een kop tussen twee regels ---, met daarin title, date en summary.");
            return null;
        }

        if (Fields(front, Problem) is not { } fields)
        {
            return null;
        }

        string? Field(string key) => fields.TryGetValue(key, out var field) ? field.Value.Trim() : null;
        int LineOf(string key) => fields.TryGetValue(key, out var field) ? field.Line : front.Line + 1;

        string title = Field("title") ?? "";
        string summary = Field("summary") ?? "";
        if (title.Length is 0 or > 120)
        {
            Problem(LineOf("title"), "title is nodig, en hoogstens 120 tekens lang.");
        }

        if (summary.Length is 0 or > 300)
        {
            Problem(LineOf("summary"), "summary is nodig: één of twee zinnen voor de lijst en voor zoekmachines, hoogstens 300 tekens.");
        }

        DateOnly date = Date(Field("date"), "date", LineOf("date"), Problem) ?? default;
        DateOnly? updated = Field("updated") is { } changed ? Date(changed, "updated", LineOf("updated"), Problem) : null;
        if (updated < date)
        {
            Problem(LineOf("updated"), "updated ligt voor date.");
        }

        bool draft = false;
        if (Field("draft") is { } concept && !bool.TryParse(concept, out draft))
        {
            Problem(LineOf("draft"), $"draft is true of false, niet '{concept}'.");
        }

        List<TocItem> chapters = [];
        foreach (HeadingBlock heading in document.Descendants<HeadingBlock>())
        {
            string? id = heading.GetAttributes().Id;
            if (heading.Level == 1)
            {
                Problem(heading.Line + 1, "een # kop is de titel, en die staat al bovenaan: begin een hoofdstuk met ##.");
            }
            else if (Taken.Contains(id))
            {
                Problem(heading.Line + 1, $"een kop mag niet '{id}' heten: dat adres gebruikt de pagina zelf.");
            }
            else if (heading.Level == 2 && id is not null)
            {
                chapters.Add(new(id, PlainText(heading.Inline)));
            }
        }

        List<Permalink> links = [];
        foreach (FencedCodeBlock fence in document.Descendants<FencedCodeBlock>())
        {
            if (string.Equals(fence.Info?.Trim(), CodeRenderer.GitHub, StringComparison.OrdinalIgnoreCase))
            {
                if (Permalink.Parse(fence.Lines.ToString(), out string? problem) is { } link)
                {
                    links.Add(link);
                }
                else
                {
                    Problem(fence.Line + 2, problem!);
                }
            }
        }

        int words = WordCount().Count(text[(front.Span.End + 1)..]);
        return problems.Count > before ? null : new(slug, title, date, summary, draft, updated, text, chapters, links, Math.Max(1, (int)Math.Round(words / 200.0)));
    }

    /// <summary>The fields of the head, or null when it is no YAML at all.</summary>
    private static Dictionary<string, (string Value, int Line)>? Fields(YamlFrontMatterBlock front, Action<int, string> problem)
    {
        Dictionary<string, (string, int)> fields = [];
        // The block holds the --- lines too; the YAML starts on the line after the first one.
        string yaml = string.Join("\n", front.Lines.Lines.Take(front.Lines.Count).Select(line => line.Slice.ToString()).Where(line => line.Trim() != "---"));
        int firstLine = front.Line + 2;
        YamlStream stream = [];
        try
        {
            stream.Load(new StringReader(yaml));
        }
        catch (YamlException e)
        {
            problem(firstLine + (int)e.Start.Line - 1, $"de kop is geen geldige YAML ({(e.InnerException ?? e).Message}). Staat er een dubbele punt in een tekst? Zet die tekst dan tussen aanhalingstekens.");
            return null;
        }

        if (stream.Documents.FirstOrDefault()?.RootNode is not YamlMappingNode map)
        {
            problem(firstLine, "de kop bestaat uit regels als title: Mijn titel.");
            return null;
        }

        foreach ((YamlNode key, YamlNode value) in map.Children)
        {
            string name = key.ToString();
            int line = firstLine + (int)key.Start.Line - 1;
            if (!Keys.Contains(name))
            {
                problem(line, $"'{name}' kent de blog niet. Wel: {string.Join(", ", Keys)}.");
            }
            else if (value is YamlScalarNode { Value: { } text })
            {
                fields[name] = (text, line);
            }
            else
            {
                problem(line, $"{name} is één waarde, geen lijst.");
            }
        }

        return fields;
    }

    private static DateOnly? Date(string? text, string name, int line, Action<int, string> problem)
    {
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
        {
            return date;
        }

        problem(line, $"{name} is een datum als 2026-12-16{(text is null ? ", en die ontbreekt" : $", niet '{text}'")}.");
        return null;
    }

    private static string PlainText(ContainerInline? inline) =>
        inline is null ? "" : string.Concat(inline.Descendants().Select(part => part switch
        {
            LiteralInline literal => literal.Content.ToString(),
            CodeInline code => code.Content,
            _ => "",
        }));

    /// <summary>Markdown as GitHub writes it, plus a class or id in braces ({.callout}) after a paragraph or
    /// heading. HTML in a post is passed on: the Content-Security-Policy still refuses scripts in it.</summary>
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UsePipeTables()
        .UseTaskLists()
        .UseFootnotes()
        .UseAutoLinks()
        .UseEmphasisExtras()
        .UseGenericAttributes()
        .Build();

    private static string Render(string markdown, Snippets snippets)
    {
        MarkdownDocument document = Markdown.Parse(markdown, Pipeline);
        foreach (Table table in document.Descendants<Table>())
        {
            table.GetAttributes().AddClass("data");
        }

        foreach (QuoteBlock quote in document.Descendants<QuoteBlock>())
        {
            quote.GetAttributes().AddClass("quote");
        }

        using StringWriter writer = new();
        HtmlRenderer renderer = new(writer);
        Pipeline.Setup(renderer);
        renderer.ObjectRenderers.ReplaceOrAdd<CodeBlockRenderer>(new CodeRenderer(snippets));
        renderer.Render(document);
        return writer.ToString();
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

    [GeneratedRegex(@"\w+")]
    private static partial Regex WordCount();
}
