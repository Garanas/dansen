using System.Net;
using System.Text;
using ColorCode;
using ColorCode.Common;
using ColorCode.Parsing;

namespace Cv.Server.Blog;

/// <summary>Colours code on the server (ColorCode), as spans with the classes of the house style (.tk-*, code.css).
/// A language ColorCode does not know keeps its name above the code, without colours.</summary>
public static class Highlighter
{
    /// <summary>A language: the name a reader sees, and its colours if ColorCode has them.</summary>
    public sealed record Language(string Name, ILanguage? Colours);

    private static readonly Dictionary<string, Language> Known = Build();

    /// <summary>The language of a fence (```cs) or a file extension (.cs), or null when it is unknown.</summary>
    public static Language? Find(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : Known.GetValueOrDefault(name.Trim().TrimStart('.'));

    /// <summary>The language of a file, by its extension or its whole name (Dockerfile).</summary>
    public static Language? OfFile(string fileName) => Find(fileName) ?? Find(Path.GetExtension(fileName));

    /// <summary>The code as HTML: escaped, and in spans when the language has colours.</summary>
    public static string Html(string code, Language? language) =>
        language?.Colours is { } colours ? new Spans().Format(code, colours) : WebUtility.HtmlEncode(code);

    private static Dictionary<string, Language> Build()
    {
        Dictionary<string, Language> known = new(StringComparer.OrdinalIgnoreCase);
        void Add(string name, ILanguage? colours, params string[] aliases)
        {
            foreach (string alias in aliases)
            {
                known[alias] = new(name, colours);
            }
        }

        Add("C#", Languages.CSharp, "cs", "csharp", "c#", "csx");
        Add("JavaScript", Languages.JavaScript, "js", "javascript", "mjs", "cjs");
        Add("TypeScript", Languages.Typescript, "ts", "typescript");
        Add("JSON", Languages.FindById("json"), "json");
        Add("HTML", Languages.Html, "html", "htm");
        Add("XML", Languages.Xml, "xml", "csproj", "props", "targets", "svg", "xaml", "config");
        Add("CSS", Languages.Css, "css");
        Add("SQL", Languages.Sql, "sql");
        Add("PowerShell", Languages.PowerShell, "ps", "ps1", "psm1", "powershell", "pwsh");
        Add("Python", Languages.Python, "py", "python");
        Add("Java", Languages.Java, "java");
        Add("C++", Languages.Cpp, "cpp", "c++", "cc", "h", "hpp");
        Add("F#", Languages.FSharp, "fs", "fsharp", "f#", "fsx");
        Add("PHP", Languages.Php, "php");
        Add("Visual Basic", Languages.VbDotNet, "vb", "vbnet");
        Add("Markdown", Languages.Markdown, "md", "markdown");
        Add("Haskell", Languages.Haskell, "hs", "haskell");
        // Named, not coloured: ColorCode does not know them.
        Add("YAML", null, "yaml", "yml");
        Add("Shell", null, "sh", "bash", "shell", "zsh", "console");
        Add("Razor", null, "razor", "cshtml");
        Add("Dockerfile", null, "dockerfile");
        Add("TOML", null, "toml");
        Add("INI", null, "ini", "editorconfig");
        Add("Diff", null, "diff", "patch");
        Add("Go", null, "go");
        Add("Rust", null, "rs", "rust");
        Add("Lua", null, "lua");
        Add("Tekst", null, "text", "txt", "plain");
        return known;
    }

    /// <summary>The scopes ColorCode finds, as spans with one of eight classes; the rest stays plain text.</summary>
    private static string? ClassOf(string scope) => scope switch
    {
        ScopeName.Keyword or ScopeName.ControlKeyword or ScopeName.PreprocessorKeyword or ScopeName.PseudoKeyword
            or ScopeName.Intrinsic or ScopeName.BuiltinValue or ScopeName.JsonConst or ScopeName.PowerShellOperator => "tk-key",
        ScopeName.String or ScopeName.StringCSharpVerbatim or ScopeName.StringEscape or ScopeName.XmlAttributeValue
            or ScopeName.HtmlAttributeValue or ScopeName.JsonString or ScopeName.CssPropertyValue or ScopeName.XmlCDataSection => "tk-str",
        ScopeName.Comment or ScopeName.XmlComment or ScopeName.HtmlComment or ScopeName.XmlDocComment or ScopeName.XmlDocTag => "tk-com",
        ScopeName.ClassName or ScopeName.Type or ScopeName.TypeVariable or ScopeName.NameSpace or ScopeName.Constructor
            or ScopeName.PowerShellType => "tk-type",
        ScopeName.Number or ScopeName.JsonNumber => "tk-num",
        ScopeName.HtmlElementName or ScopeName.XmlName or ScopeName.CssSelector or ScopeName.JsonKey or ScopeName.MarkdownHeader => "tk-name",
        ScopeName.HtmlAttributeName or ScopeName.XmlAttribute or ScopeName.CssPropertyName or ScopeName.Attribute
            or ScopeName.PowerShellAttribute or ScopeName.PowerShellParameter or ScopeName.PowerShellVariable => "tk-attr",
        ScopeName.BuiltinFunction or ScopeName.SqlSystemFunction or ScopeName.PowerShellCommand => "tk-fn",
        _ => null,
    };

    /// <summary>One use: ColorCode hands over the code in pieces, each with its scopes (nested, from the start of the
    /// piece).</summary>
    private sealed class Spans() : CodeColorizerBase(null, null)
    {
        private readonly StringBuilder html = new();

        public string Format(string code, ILanguage language)
        {
            languageParser.Parse(code, language, Write);
            return html.ToString();
        }

        protected override void Write(string parsedSourceCode, IList<Scope> scopes) => Write(parsedSourceCode, scopes, 0, parsedSourceCode.Length);

        private void Write(string text, IEnumerable<Scope> scopes, int from, int to)
        {
            int at = from;
            foreach (Scope scope in scopes.OrderBy(scope => scope.Index))
            {
                // Overlapping or outside its parent: ColorCode should not, but then the text is written once, plain.
                if (scope.Index < at || scope.Index + scope.Length > to)
                {
                    continue;
                }

                html.Append(WebUtility.HtmlEncode(text[at..scope.Index]));
                string? name = ClassOf(scope.Name);
                if (name is not null)
                {
                    html.Append("<span class=\"").Append(name).Append("\">");
                }

                Write(text, scope.Children, scope.Index, scope.Index + scope.Length);
                if (name is not null)
                {
                    html.Append("</span>");
                }

                at = scope.Index + scope.Length;
            }

            html.Append(WebUtility.HtmlEncode(text[at..to]));
        }
    }
}
