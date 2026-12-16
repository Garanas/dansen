using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class DataTests
{
    [TestMethod]
    public async Task Csv_becomes_json_and_keeps_the_zeros()
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.GetByLabel("Je gegevens").FillAsync("naam;telefoon;bedrag;bio;nummer\nNoor;0612345678;86,50;true;12345678901234567890\nSam;007;4;false;1");

        await Expect(page.Locator("#detected")).ToHaveTextAsync("Herken het zelf (CSV)");
        await Expect(page.Locator("#result")).ToContainTextAsync("\"telefoon\": \"0612345678\"");
        await Expect(page.Locator("#result")).ToContainTextAsync("\"bedrag\": 86.50");
        await Expect(page.Locator("#result")).ToContainTextAsync("\"bio\": true");
        await Expect(page.Locator("#result")).ToContainTextAsync("\"nummer\": \"12345678901234567890\"");
        await Expect(page.Locator("#notes")).ToContainTextAsync("“telefoon” (0612345678) blijft tekst");

        await page.Locator("#to").SelectOptionAsync("yaml");
        await Expect(page.Locator("#result")).ToContainTextAsync("telefoon: '0612345678'");
    }

    [TestMethod]
    public async Task Json_becomes_a_csv_for_dutch_excel()
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.GetByLabel("Je gegevens").FillAsync("""[{"naam":"Café","adres":{"stad":"Ede"},"prijs":2.5},{"naam":"=1+1","lijst":[1,2]}]""");
        await page.Locator("#to").SelectOptionAsync("csv");
        await Expect(page.Locator("#result")).ToHaveTextAsync("naam;adres.stad;prijs;lijst\nCafé;Ede;2,5;\n=1+1;;;[1,2]");
        await Expect(page.Locator("#notes")).ToContainTextAsync("Excel ziet dit als een formule: =1+1");

        await page.GetByLabel("Formules onschadelijk maken").CheckAsync();
        await Expect(page.Locator("#result")).ToContainTextAsync("'=1+1");

        IDownload file = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als bestand" }).ClickAsync());
        Assert.AreEqual("gegevens.csv", file.SuggestedFilename);
        byte[] bytes = await File.ReadAllBytesAsync(await file.PathAsync());
        CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3], "Excel herkent UTF-8 aan de BOM.");
        StringAssert.StartsWith(Encoding.UTF8.GetString(bytes[3..]), "naam;adres.stad;prijs;lijst\r\nCafé;");
    }

    [TestMethod]
    [DataRow("a: 1\nb: 2\na: 3", "regel 3", "Deze naam staat er al")]
    [DataRow("{\n\"a\": 1,\n}", "regel 2", "komma")]
    [DataRow("a,b\n1,2\n\"x,3\n4,5", "regel 3", "nergens meer dichtgaat")]
    [DataRow("<a/>", "regel 1", "XML of HTML")]
    public async Task Says_in_dutch_what_is_wrong_and_where(string source, string line, string message)
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.GetByLabel("Je gegevens").FillAsync(source);
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync(line);
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync(message);
        await Expect(page.Locator("#made")).ToBeHiddenAsync();

        await page.GetByLabel("Je gegevens").FillAsync("");
        await Expect(page.Locator("#error")).ToBeHiddenAsync();
        await Expect(page.Locator("#result")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task Yaml_keeps_no_and_stops_a_bomb()
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.GetByLabel("Je gegevens").FillAsync("land: NO\n__proto__: 1\nbasis: &b {x: 1}\nkopie: {<<: *b, y: 2}\nlang: 12345678901234567890");
        await Expect(page.Locator("#whole-result")).ToHaveTextAsync(new Regex("\"land\": \"NO\",\\s+\"__proto__\": 1.*\"kopie\": \\{\\s+\"x\": 1,\\s+\"y\": 2\\s+\\},\\s+\"lang\": 12345678901234567890", RegexOptions.Singleline), new() { UseInnerText = false });

        StringBuilder bomb = new("a0: &a0 [x, x]\n");
        for (int i = 1; i < 40; i++)
        {
            bomb.Append($"a{i}: &a{i} [*a{i - 1}, *a{i - 1}]\n");
        }

        await page.GetByLabel("Je gegevens").FillAsync(bomb.ToString());
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("te groot");
    }

    [TestMethod]
    public async Task Reads_an_old_excel_file_and_saves_under_its_name()
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.Locator("#file").SetInputFilesAsync(new FilePayload { Name = "klanten.csv", MimeType = "text/csv", Buffer = Encoding.Latin1.GetBytes("naam;stad\r\nZoë;Ede\r\n") });
        await Expect(page.Locator("#result")).ToContainTextAsync("\"naam\": \"Zoë\"");
        IDownload file = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als bestand" }).ClickAsync());
        Assert.AreEqual("klanten.json", file.SuggestedFilename);
    }

    [TestMethod]
    public async Task The_story_writes_three_ways_and_finds_norway()
    {
        IPage page = await Site.OpenAsync("gereedschap/gegevens");
        await page.GetByLabel("Product").FillAsync("melk, vol");
        await Expect(page.Locator("#paper-csv mark")).ToHaveTextAsync("\"melk, vol\",2");
        await Expect(page.Locator("#paper-json mark")).ToContainTextAsync("\"product\": \"melk, vol\"");
        await Expect(page.Locator("#paper-yaml mark")).ToContainTextAsync("- product: melk, vol");

        await Expect(page.Locator("#reading-old")).ToHaveTextAsync("false");
        await Expect(page.Locator("#reading-new")).ToHaveTextAsync("\"NO\"");
        await page.GetByRole(AriaRole.Button, new() { Name = "begint: 22:30" }).ClickAsync();
        await Expect(page.Locator("#reading-old")).ToHaveTextAsync("1350");
        await page.GetByLabel("Met aanhalingstekens eromheen").CheckAsync();
        await Expect(page.Locator("#reading-old")).ToHaveTextAsync("\"22:30\"");

        await page.GetByRole(AriaRole.Button, new() { Name = "Meer rijen" }).ClickAsync();
        await Expect(page.Locator("[data-way-shown=rows]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-way-shown=columns]")).ToBeHiddenAsync();
    }
}
