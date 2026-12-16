using System.Net;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Cv.Server.Blog;

/// <summary>Writes a block of code in a post as the house style's code block (the markup of
/// src/Shared/Sites.Ui/Components/CodeBlock.razor: keep both in step), with a copy button that site.js runs.
/// A fence named github holds a permalink: its code once fetched, else a link to it.</summary>
internal sealed class CodeRenderer(Snippets snippets) : HtmlObjectRenderer<CodeBlock>
{
    public const string GitHub = "github";

    private int count;

    protected override void Write(HtmlRenderer renderer, CodeBlock block)
    {
        string info = (block as FencedCodeBlock)?.Info?.Trim() ?? "";
        string text = block.Lines.ToString();
        if (info.Equals(GitHub, StringComparison.OrdinalIgnoreCase))
        {
            // Posts.Load has checked it.
            Permalink link = Permalink.Parse(text, out _)!;
            Highlighter.Language? language = Highlighter.OfFile(link.FileName);
            string source = $"<a href=\"{WebUtility.HtmlEncode(link.Web)}\">{WebUtility.HtmlEncode(link.Label)}</a>";
            if (snippets.Find(link) is { } code)
            {
                Figure(renderer, language?.Name ?? "Code", source, code, language, link.First);
            }
            else
            {
                renderer.Write("<figure class=\"code-block\"><figcaption class=\"code-head\"><span class=\"code-lang\">")
                    .Write(WebUtility.HtmlEncode(language?.Name ?? "Code")).Write("</span>").Write(source)
                    .Write("</figcaption><p class=\"code-note\">Deze code staat op GitHub: volg de link hierboven.</p></figure>\n");
            }

            return;
        }

        Highlighter.Language? named = Highlighter.Find(info);
        string name = named?.Name ?? (info.Length > 0 ? info : "Code");
        Figure(renderer, name, null, text, named, null);
    }

    private void Figure(HtmlRenderer renderer, string name, string? source, string code, Highlighter.Language? language, int? firstLine)
    {
        string id = $"code-{++count}";
        renderer.Write("<figure class=\"code-block\"><figcaption class=\"code-head\"><span class=\"code-lang\">")
            .Write(WebUtility.HtmlEncode(name)).Write("</span>");
        if (source is not null)
        {
            renderer.Write(source);
        }

        renderer.Write($"<button class=\"btn-secondary small\" type=\"button\" data-copy=\"{id}\" aria-label=\"Kopieer de code\">Kopieer</button>")
            .Write("</figcaption><div class=\"code-body\">");
        if (firstLine is int first)
        {
            int lines = code.Split('\n').Length;
            renderer.Write("<pre class=\"code-lines\" aria-hidden=\"true\">")
                .Write(string.Join("\n", Enumerable.Range(first, lines))).Write("</pre>");
        }

        renderer.Write($"<pre class=\"code-text\" tabindex=\"0\"><code id=\"{id}\">")
            .Write(Highlighter.Html(code, language)).Write("</code></pre></div></figure>\n");
    }
}
