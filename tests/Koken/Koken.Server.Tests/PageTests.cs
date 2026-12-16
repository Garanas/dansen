using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Koken.Server.Tests;

/// <summary>What a search engine or a link preview gets to read, with the example recipes.</summary>
[TestClass]
public sealed class PageTests
{
    private static string dataPath = "";
    private static WebApplicationFactory<Program> server = null!;
    private static HttpClient client = null!;

    [ClassInitialize]
    public static void Start(TestContext _)
    {
        dataPath = Path.Combine(Path.GetTempPath(), "koken-tests", Guid.NewGuid().ToString("N"));
        server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Data:SampleRecipes", "true");
            // The app's own files (index.html) are static web assets of the Viewer: only Development finds them itself.
            builder.UseStaticWebAssets();
        });
        client = server.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://koken.test") });
    }

    [ClassCleanup]
    public static void Stop()
    {
        server.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static async Task<string> Page(string path, HttpStatusCode status = HttpStatusCode.OK)
    {
        HttpResponseMessage response = await client.GetAsync(path);
        Assert.AreEqual(status, response.StatusCode, path);
        Assert.AreEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadAsStringAsync();
    }

    [TestMethod]
    public async Task ARecipeIsARecipeForSearchEngines()
    {
        string html = await Page("/recepten/boerenkoolstamppot");
        StringAssert.Contains(WebUtility.HtmlDecode(html), "<title>Boerenkoolstamppot · Koken</title>");
        StringAssert.Contains(html, "content=\"Met rookworst en een kuiltje jus.\"");
        StringAssert.Contains(html, "<link rel=\"canonical\" href=\"https://koken.test/recepten/boerenkoolstamppot\" />");
        StringAssert.Contains(html, "<meta property=\"og:type\" content=\"article\" />");
        StringAssert.Contains(html, "<meta property=\"og:site_name\" content=\"Koken\" />");

        using JsonDocument json = JsonDocument.Parse(Regex.Match(html, "<script type=\"application/ld\\+json\">(.*?)</script>").Groups[1].Value);
        JsonElement recipe = json.RootElement;
        Assert.AreEqual("Recipe", recipe.GetProperty("@type").GetString());
        Assert.AreEqual("4 personen", recipe.GetProperty("recipeYield").GetString());
        Assert.AreEqual("PT40M", recipe.GetProperty("totalTime").GetString());
        string[] ingredients = [.. recipe.GetProperty("recipeIngredient").EnumerateArray().Select(i => i.GetString()!)];
        CollectionAssert.Contains(ingredients, "1,2 kg aardappelen, kruimig, geschild");
        CollectionAssert.Contains(ingredients, "1 rookworst");
        CollectionAssert.Contains(ingredients, "zout");
        CollectionAssert.AreEqual(new[] { "grote pan", "pureestamper" }, recipe.GetProperty("tool").EnumerateArray().Select(i => i.GetString()).ToArray());
        Assert.AreEqual("HowToStep", recipe.GetProperty("recipeInstructions")[0].GetProperty("@type").GetString());
    }

    [TestMethod]
    public async Task OnlyPagesThatExistAreFoundAndListed()
    {
        StringAssert.Contains(await Page("/"), "\"@type\":\"WebSite\"");
        foreach (string path in new[] { "/lijst", "/lijst/delen", "/lijst/ontvangen", "/beheer", "/beheer/ingredienten", "/beheer/kruiden", "/beheer/keukenspullen", "/beheer/eenheden", "/beheer/recepten/nieuw" })
        {
            StringAssert.Contains(await Page(path), "noindex");
        }

        foreach (string path in new[] { "/recepten/bestaat-niet", "/recepten", "/iets-anders" })
        {
            StringAssert.Contains(await Page(path, HttpStatusCode.NotFound), "noindex");
        }

        string sitemap = await client.GetStringAsync("/sitemap.xml");
        StringAssert.Contains(sitemap, "<loc>https://koken.test/</loc>");
        StringAssert.Contains(sitemap, "<loc>https://koken.test/recepten/boerenkoolstamppot</loc>");
        Assert.IsFalse(sitemap.Contains("beheer"));
        string robots = await client.GetStringAsync("/robots.txt");
        StringAssert.Contains(robots, "Disallow: /beheer\n");
        StringAssert.Contains(robots, "Sitemap: https://koken.test/sitemap.xml");
    }
}
