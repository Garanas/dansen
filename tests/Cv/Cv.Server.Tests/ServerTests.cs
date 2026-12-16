using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cv.Server.Content;
using Cv.Server.Tools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Cv.Server.Tests;

/// <summary>The pages as a search engine gets them: no script runs here.</summary>
[TestClass]
public sealed class ServerTests
{
    private static WebApplicationFactory<Program> factory = null!;
    private static HttpClient client = null!;

    [ClassInitialize]
    public static void Start(TestContext _)
    {
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            FakeGitHub.Use(builder, new FakeGitHub());
        });
        client = factory.CreateClient();
    }

    [ClassCleanup]
    public static void Stop() => factory.Dispose();

    [TestMethod]
    public async Task The_cv_is_complete_without_scripts()
    {
        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/"));
        Resume resume = factory.Services.GetRequiredService<Resume>();
        Assert.Contains(resume.Profile.Intro, html);
        foreach (ResumeItem item in resume.Projects)
        {
            Assert.Contains(item.Title, html);
        }

        Assert.AreEqual(resume.Profile.Name, Data(html).GetProperty("name").GetString());
    }

    [TestMethod]
    public async Task No_drafts_in_production()
    {
        Resume resume = factory.Services.GetRequiredService<Resume>();
        Assert.IsFalse(resume.Work.Concat(resume.Projects).Concat(resume.Education).Concat(resume.Certificates).Any(item => item.Draft));
        Assert.DoesNotContain("badge draft", await client.GetStringAsync("/"));
    }

    [TestMethod]
    public async Task Every_tool_has_a_page_with_its_own_head_and_a_story()
    {
        foreach (Tool tool in ToolCatalog.All)
        {
            string html = WebUtility.HtmlDecode(await client.GetStringAsync($"/gereedschap/{tool.Slug}"));
            Assert.Contains($"<title>{tool.Name} · Jip Wijnia</title>", html);
            Assert.Contains($"href=\"http://localhost/gereedschap/{tool.Slug}\"", html);
            Assert.Contains($"js/tools/{tool.Slug}.", html);
            Assert.AreEqual("WebApplication", Data(html).GetProperty("@type").GetString());
            Assert.IsTrue(Regex.Count(html, "<section class=\"chapter\"") >= 3, $"{tool.Slug} heeft te weinig hoofdstukken.");
            Assert.AreEqual(1, Regex.Count(html, "<h1"));
        }
    }

    [TestMethod]
    public async Task Every_story_points_to_where_to_learn_more()
    {
        foreach (Tool tool in ToolCatalog.All)
        {
            string html = await client.GetStringAsync($"/gereedschap/{tool.Slug}");
            Assert.Contains("Verder kijken en lezen", html, $"{tool.Slug} heeft geen bronnen.");
            string[] links = [.. Regex.Matches(html, "<li><a class=\"card\" href=\"(https://[^\"]+)\" rel=\"noopener external\"").Select(match => match.Groups[1].Value)];
            Assert.IsGreaterThanOrEqualTo(2, links.Length, $"{tool.Slug} heeft te weinig bronnen.");
            Assert.HasCount(links.Length, links.Distinct(), $"{tool.Slug} noemt een bron twee keer.");
        }

        Assert.Contains("href=\"https://www.youtube.com/watch?v=w5ebcowAJD8\"", await client.GetStringAsync("/gereedschap/qr-code"));
    }

    [TestMethod]
    [DataRow("/bestaat-niet")]
    [DataRow("/gereedschap/bestaat-niet")]
    [DataRow("/niet-gevonden")]
    [DataRow("/blog/bestaat-niet")]
    [DataRow("/blog/nog-niet-af")]
    public async Task What_does_not_exist_is_a_404_with_a_page(string path)
    {
        HttpResponseMessage response = await client.GetAsync(path);
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Eindpunt", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task Robots_and_the_sitemap_lead_to_every_page()
    {
        Assert.Contains("sitemap.xml", await client.GetStringAsync("/robots.txt"));
        string sitemap = await client.GetStringAsync("/sitemap.xml");
        // The cv, the list of tools, every tool, the blog and its two posts that are not a draft.
        Assert.AreEqual(ToolCatalog.All.Count + 5, Regex.Count(sitemap, "<loc>"));
        Assert.Contains("<loc>http://localhost/blog/brood-bakken</loc>", sitemap);
        Assert.Contains("<lastmod>2026-03-01</lastmod>", sitemap);
        foreach (Match match in Regex.Matches(sitemap, "<loc>(.*?)</loc>"))
        {
            Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync(match.Groups[1].Value)).StatusCode, match.Value);
        }
    }

    [TestMethod]
    public async Task Answers_HEAD_and_sends_the_security_headers()
    {
        HttpResponseMessage response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/gereedschap"));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.AreEqual("ok", await client.GetStringAsync("/healthz"));
    }

    [TestMethod]
    public async Task Shows_a_visitor_from_the_internet_whose_name_takes_a_while()
    {
        // Locally the address is ::1 or none, and the name is not looked up. On the internet it is, and the page
        // must wait for it: 203.0.113.7 is an address for examples, its name lookup never answers quickly.
        using WebApplicationFactory<Program> visited = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddTransient<IStartupFilter, FromTheInternet>()));
        using HttpResponseMessage response = await visited.CreateClient().GetAsync("/gereedschap/mijn-ip");
        string html = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, html);
        StringAssert.Contains(html, "203.0.113.7");
    }

    private sealed class FromTheInternet : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, then) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
                return then(context);
            });
            next(app);
        };
    }

    [TestMethod]
    public void Reads_the_languages_most_wanted_first()
    {
        var languages = Cv.Server.Tools.Connection.Visit.Languages("en;q=0.8, nl-NL ,nl;q=0.9,fr;q=x");
        CollectionAssert.AreEqual(new[] { "nl-NL", "fr", "nl", "en" }, languages.Select(language => language.Language).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 1, 0.9, 0.8 }, languages.Select(language => language.Weight).ToArray());
    }

    private static JsonElement Data(string html) =>
        JsonDocument.Parse(Regex.Match(html, "<script type=\"application/ld\\+json\">(.*?)</script>").Groups[1].Value).RootElement;
}
