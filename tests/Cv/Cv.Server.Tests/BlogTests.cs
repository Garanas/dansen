using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cv.Server.Blog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Cv.Server.Tests;

/// <summary>The blog with the posts in tests/Cv/blog, as a search engine gets it, and the checks on a post.</summary>
[TestClass]
public sealed class BlogTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    [TestMethod]
    public async Task Lists_the_posts_newest_first_without_drafts()
    {
        using WebApplicationFactory<Program> site = Site(new FakeGitHub());
        string html = WebUtility.HtmlDecode(await site.CreateClient().GetStringAsync("/blog"));

        int newer = html.IndexOf("Brood bakken met een computer", StringComparison.Ordinal);
        int older = html.IndexOf("Een eerste post", StringComparison.Ordinal);
        Assert.IsTrue(newer > 0 && older > newer, "De nieuwste post staat niet bovenaan.");
        Assert.DoesNotContain("Nog niet af", html);
        Assert.Contains("20 februari 2026", html);
        Assert.AreEqual("Blog", Data(html).GetProperty("@type").GetString());
    }

    [TestMethod]
    public async Task A_post_is_complete_without_scripts_in_the_house_style()
    {
        FakeGitHub github = new();
        using WebApplicationFactory<Program> site = Site(github);
        await CodeArrivesAsync(site);
        string html = await site.CreateClient().GetStringAsync("/blog/brood-bakken");

        Assert.Contains("<title>Brood bakken met een computer · Jip Wijnia</title>", WebUtility.HtmlDecode(html));
        Assert.AreEqual("BlogPosting", Data(html).GetProperty("@type").GetString());
        Assert.AreEqual(1, Regex.Count(html, "<h1"));
        // The house style in place of site.css, which comes in through blog.css.
        Assert.Contains("css/blog.", html);
        Assert.Contains("css/app.", html);
        Assert.DoesNotContain("css/site.", html);
        // Three chapters: a table of contents. A date in Dutch, and when it changed.
        Assert.Contains("toc-side", html);
        Assert.Contains("href=\"http://localhost/blog/brood-bakken#het-rijzen\"", html);
        Assert.Contains("1 maart 2026", html);
        Assert.Contains("class=\"quote\"", html);
        // Coloured on the server, escaped, with a copy button.
        Assert.Contains("<span class=\"tk-key\">public</span>", html);
        Assert.Contains("&lt;meel&gt;", html);
        Assert.Contains("data-copy=\"code-1\"", html);
        Assert.Contains("<span class=\"code-lang\">YAML</span>", html);
        // From GitHub: the two lines, without the indent they share, numbered as in the file, with a link to them.
        Assert.Contains("<pre class=\"code-lines\" aria-hidden=\"true\">2\n3</pre>", html);
        Assert.Contains("<span class=\"tk-key\">public</span> <span class=\"tk-key\">sealed</span> <span class=\"tk-key\">class</span> Deeg\n{", html);
        Assert.Contains($"href=\"https://github.com/voorbeeld/bakkerij/blob/{Sha}/src/Deeg.cs#L2-L3\">Deeg.cs, regels 2–3</a>", html);
        // Older and newer.
        Assert.Contains("href=\"blog/eerste-post\"", html);
        Assert.AreEqual(1, github.Requests, "Een bestand van GitHub wordt één keer opgehaald.");
    }

    [TestMethod]
    public async Task Without_GitHub_a_post_links_to_the_code()
    {
        using WebApplicationFactory<Program> site = Site(new FakeGitHub(down: true));
        string html = await site.CreateClient().GetStringAsync("/blog/brood-bakken");

        Assert.Contains("code-note", html);
        Assert.Contains($"/blob/{Sha}/src/Deeg.cs#L2-L3", html);
        Assert.Contains("<span class=\"tk-key\">public</span>", html, "De rest van de post staat er gewoon.");
    }

    [TestMethod]
    public async Task Other_pages_keep_their_own_style_and_the_menu_names_the_blog_and_the_hobbies()
    {
        using WebApplicationFactory<Program> site = Site(new FakeGitHub());
        string html = WebUtility.HtmlDecode(await site.CreateClient().GetStringAsync("/gereedschap"));

        Assert.Contains("css/site.", html);
        Assert.DoesNotContain("css/app.", html);
        Assert.Contains("<a href=\"/blog\">Blog</a>", html);
        Assert.Contains("<a href=\"/#hobbys\">Hobby's</a>", html);
        Assert.Contains("<h2>Hobby's</h2>", html);
    }

    [TestMethod]
    public void The_real_posts_are_correct()
    {
        // The posts in src/Cv/Cv.Server/Content/blog, drafts too: a mistake would stop the server.
        Posts posts = Posts.Load(Path.Combine(AppContext.BaseDirectory, "Content", "blog"), showDrafts: true, new Snippets());
        Assert.IsTrue(posts.All.All(post => post.Title.Length > 0));
    }

    [TestMethod]
    public void A_mistake_in_a_post_names_its_file_and_line()
    {
        List<string> problems = [];
        Post? post = Posts.Read("Mijn_Post", """
            ---
            title: Een titel
            date: 16-12-2026
            tags: [een]
            ---

            # Een tweede titel

            ```github
            https://github.com/voorbeeld/bakkerij/blob/main/src/Deeg.cs#L2-L3
            ```
            """, problems);

        Assert.IsNull(post);
        string all = string.Join("\n", problems);
        Assert.Contains("blog/Mijn_Post.md: de naam van het bestand", all);
        Assert.Contains("blog/Mijn_Post.md, regel 3: date is een datum als 2026-12-16, niet '16-12-2026'.", all);
        Assert.Contains("blog/Mijn_Post.md, regel 4: 'tags' kent de blog niet.", all);
        Assert.Contains("summary is nodig", all);
        Assert.Contains("blog/Mijn_Post.md, regel 7: een # kop is de titel", all);
        Assert.Contains("blog/Mijn_Post.md, regel 10: 'main' is geen commit.", all);
    }

    [TestMethod]
    public void A_post_without_a_head_is_refused()
    {
        List<string> problems = [];
        Assert.IsNull(Posts.Read("zonder-kop", "Alleen tekst.", problems));
        Assert.Contains("begint met een kop", problems.Single());
    }

    [TestMethod]
    [DataRow("https://github.com/a/b/blob/" + Sha + "/x.cs", "noem de regels")]
    [DataRow("https://github.com/a/b/blob/" + Sha + "/x.cs#L5-L2", "kloppen niet")]
    [DataRow("https://github.com/a/b/blob/" + Sha + "/x.cs#L1-L401", "hoogstens 400")]
    [DataRow("https://gitlab.com/a/b/blob/" + Sha + "/x.cs#L1", "is een link als")]
    public void A_permalink_names_a_commit_and_its_lines(string link, string problem)
    {
        Assert.IsNull(Permalink.Parse(link, out string? found));
        Assert.Contains(problem, found!);
    }

    [TestMethod]
    public void A_permalink_cuts_its_lines_from_the_file()
    {
        Permalink link = Permalink.Parse($"https://github.com/a/b/blob/{Sha}/src/Mijn%20Deeg.cs#L7", out _)!;
        Assert.AreEqual("Mijn Deeg.cs, regel 7", link.Label);
        Assert.AreEqual($"https://raw.githubusercontent.com/a/b/{Sha}/src/Mijn%20Deeg.cs", link.Raw);
        Assert.AreEqual("x();", link.Cut(string.Join("\r\n", Enumerable.Range(1, 9).Select(i => i == 7 ? "        x();" : ""))));
        Assert.ThrowsExactly<InvalidDataException>(() => link.Cut("een regel"));
    }

    [TestMethod]
    public void Colours_what_it_knows_and_escapes_everything()
    {
        Assert.AreEqual("<span class=\"tk-key\">var</span> x = <span class=\"tk-str\">&quot;&lt;b&gt;&quot;</span>;",
            Highlighter.Html("var x = \"<b>\";", Highlighter.Find("cs")));
        Assert.AreEqual("a: &lt;b&gt;", Highlighter.Html("a: <b>", Highlighter.Find("yaml")));
        Assert.AreEqual("YAML", Highlighter.OfFile("docker-compose.yml")!.Name);
        Assert.AreEqual("Dockerfile", Highlighter.OfFile("Dockerfile")!.Name);
        Assert.IsNull(Highlighter.Find("onbekend"));
    }

    private static WebApplicationFactory<Program> Site(FakeGitHub github) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            FakeGitHub.Use(builder, github);
        });

    /// <summary>The server fetches the code after it starts.</summary>
    private static async Task CodeArrivesAsync(WebApplicationFactory<Program> site)
    {
        Snippets snippets = site.Services.GetRequiredService<Snippets>();
        for (int i = 0; i < 100 && snippets.Version == 0; i++)
        {
            await Task.Delay(50);
        }

        Assert.AreEqual(1, snippets.Version, "De code van GitHub kwam niet aan.");
    }

    private static JsonElement Data(string html) =>
        JsonDocument.Parse(Regex.Match(html, "<script type=\"application/ld\\+json\">(.*?)</script>").Groups[1].Value).RootElement;
}
