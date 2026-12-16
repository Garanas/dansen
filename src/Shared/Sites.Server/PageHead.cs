using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sites.Server;

/// <summary>The head of one page of the app, filled into index.html by the server, so a search engine or a link
/// preview sees what the page is about without running the app.</summary>
/// <param name="Title">As the browser tab shows it.</param>
/// <param name="Description">Plain text, a sentence or two (<see cref="Short"/>).</param>
/// <param name="Image">The name of a photo (<see cref="PhotoStore"/>) to show with a shared link.</param>
/// <param name="Article">A page about one thing, rather than a list.</param>
/// <param name="Index">False for what search engines should leave out.</param>
/// <param name="Found">False for a page that does not exist: served as a 404.</param>
/// <param name="Data">What the page is in schema.org terms (JSON-LD); gets the address of the site.</param>
public sealed partial record PageHead(string Title, string Description, string? Image = null, bool Article = false, bool Index = true, bool Found = true,
    Action<Utf8JsonWriter, string>? Data = null)
{
    private const int DescriptionLength = 200;

    /// <summary>index.html with this head: its title and description replaced, the rest added before &lt;/head&gt;.</summary>
    /// <param name="siteName">The name of the site, as people know it.</param>
    /// <param name="site">The address of the site, with the slash at the end.</param>
    public string Apply(string html, string siteName, string site, string path)
    {
        string title = WebUtility.HtmlEncode(Title);
        string description = WebUtility.HtmlEncode(Description);
        html = TitleElement().Replace(html, _ => $"<title>{title}</title>", 1);
        html = DescriptionElement().Replace(html, _ => $"<meta name=\"description\" content=\"{description}\" />", 1);

        string url = site + path.TrimStart('/');
        StringBuilder head = new();
        if (!Index || !Found)
        {
            head.Append("    <meta name=\"robots\" content=\"noindex\" />\n");
        }
        else
        {
            head.Append($"    <link rel=\"canonical\" href=\"{WebUtility.HtmlEncode(url)}\" />\n");
        }

        head.Append($"    <meta property=\"og:site_name\" content=\"{WebUtility.HtmlEncode(siteName)}\" />\n");
        head.Append("    <meta property=\"og:locale\" content=\"nl_NL\" />\n");
        head.Append($"    <meta property=\"og:type\" content=\"{(Article ? "article" : "website")}\" />\n");
        head.Append($"    <meta property=\"og:title\" content=\"{title}\" />\n");
        head.Append($"    <meta property=\"og:description\" content=\"{description}\" />\n");
        head.Append($"    <meta property=\"og:url\" content=\"{WebUtility.HtmlEncode(url)}\" />\n");
        if (Image is not null)
        {
            head.Append($"    <meta property=\"og:image\" content=\"{WebUtility.HtmlEncode(PhotoAddress(site, Image))}\" />\n");
        }

        head.Append($"    <meta name=\"twitter:card\" content=\"{(Image is null ? "summary" : "summary_large_image")}\" />\n");
        if (Data is not null && Found)
        {
            // A data block, not a script: the Content-Security-Policy does not run it, search engines read it.
            // The writer escapes < > & as < and so on, so no text can close the element.
            using MemoryStream buffer = new();
            using (Utf8JsonWriter json = new(buffer))
            {
                json.WriteStartObject();
                json.WriteString("@context", "https://schema.org");
                Data(json, site);
                if (Article)
                {
                    json.WriteString("url", url);
                }

                json.WriteEndObject();
            }

            head.Append($"    <script type=\"application/ld+json\">{Encoding.UTF8.GetString(buffer.ToArray())}</script>\n");
        }

        return html.Replace("</head>", head + "</head>");
    }

    /// <summary>The full address of a photo, for a link preview or JSON-LD.</summary>
    public static string PhotoAddress(string site, string name) => site + Sites.Api.SharedRoutes.Photos.For(name).TrimStart('/');

    /// <summary>The first paragraph, cut at a word near <see cref="DescriptionLength"/> characters.</summary>
    public static string Short(string text)
    {
        string first = text.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        first = string.Join(' ', first.Split((char[])['\r', '\n', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
        if (first.Length <= DescriptionLength)
        {
            return first;
        }

        int cut = first.LastIndexOf(' ', DescriptionLength);
        return first[..(cut > 80 ? cut : DescriptionLength)].TrimEnd(',', ';', ':', '.') + "…";
    }

    [GeneratedRegex("<title>[^<]*</title>")]
    private static partial Regex TitleElement();

    [GeneratedRegex("<meta name=\"description\" content=\"[^\"]*\" />")]
    private static partial Regex DescriptionElement();
}
