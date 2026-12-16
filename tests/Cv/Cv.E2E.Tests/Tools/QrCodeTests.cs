using System.IO.Compression;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class QrCodeTests
{
    [TestMethod]
    public async Task Draws_another_code_for_another_text_and_for_wifi()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        string first = await DrawnAsync(page);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Link of tekst" }).FillAsync("Café €5");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("21 bij 21 vakjes, 10 bytes tekst");
        Assert.AreNotEqual(first, await DrawnAsync(page));

        await page.GetByLabel("Soort").SelectOptionAsync("wifi");
        await page.GetByLabel("Naam van het netwerk").FillAsync("a;b");
        await page.GetByLabel("Wachtwoord").FillAsync("");
        // WIFI:T:nopass;S:a\;b;P:;;
        await Expect(page.Locator("#summary")).ToHaveTextAsync("25 bij 25 vakjes, 25 bytes tekst");
        // A backslash is escaped as well: these three take six bytes.
        await page.GetByLabel("Naam van het netwerk").FillAsync(@"\\\");
        await Expect(page.Locator("#summary")).ToContainTextAsync(" 27 bytes tekst");
    }

    [TestMethod]
    public async Task Says_what_is_wrong_with_the_text_and_recovers()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        ILocator content = page.GetByRole(AriaRole.Textbox, new() { Name = "Link of tekst" });

        await content.FillAsync("");
        await Expect(page.Locator("#problem")).ToHaveTextAsync("Vul een link of tekst in.");
        await Expect(page.Locator("#code")).ToBeHiddenAsync();

        await content.FillAsync(new string('a', 2332));
        await Expect(page.Locator("#problem")).ToContainTextAsync("2.332 bytes, en er passen er hoogstens 2.331 in.");
        await page.GetByLabel("Foutcorrectie").First.SelectOptionAsync("L");
        await Expect(page.Locator("#problem")).ToBeEmptyAsync();
        await Expect(page.Locator("#code")).ToBeVisibleAsync();
        // In the story this text does not fit with the highest correction.
        await Expect(page.Locator("[data-level=H]")).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task Saves_an_svg_and_a_png()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");

        IDownload svg = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als SVG" }).ClickAsync());
        Assert.AreEqual("qr-code.svg", svg.SuggestedFilename);
        string saved = await File.ReadAllTextAsync(await svg.PathAsync());
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-4 -4 33 33\"", saved);
        Assert.Contains(await DrawnAsync(page), saved);

        IDownload png = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als PNG" }).ClickAsync());
        Assert.AreEqual("qr-code.png", png.SuggestedFilename);
        byte[] image = await File.ReadAllBytesAsync(await png.PathAsync());
        Assert.AreEqual((byte)'P', image[1]);
        int width = (image[18] << 8) | image[19];
        Assert.AreEqual(33 * 32, width, "Elk vakje hoort een heel aantal pixels breed te zijn.");
    }

    [TestMethod]
    public async Task Makes_a_zip_of_codes_from_a_csv()
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/qr-code", problems);
        // Semicolons, quotes, an accent in Windows-1252, a name twice, a forbidden character, and a row without a link.
        await ChooseAsync(page, "lijst.csv", Encoding.Latin1.GetBytes(
            "Naam;Link\r\nCafé;https://jipwijnia.nl\r\n\"a/b; \"\"c\"\"\";https://example.com\r\n\r\ncafé;https://example.org\r\nLeeg;\r\n"));

        await Expect(page.GetByLabel("De eerste rij bevat kolomnamen")).ToBeCheckedAsync();
        await Expect(page.Locator("#csv-content option:checked")).ToHaveTextAsync("Link");
        await Expect(page.Locator("#csv-name option:checked")).ToHaveTextAsync("Naam");
        await Expect(page.Locator("#problem")).ToHaveTextAsync("Overgeslagen: niets ingevuld in rij 6.");
        await Expect(page.Locator("#summary")).ToContainTextAsync("https://jipwijnia.nl (25 bij 25 vakjes");
        string first = await DrawnAsync(page);
        await page.GetByLabel("Voorbeeld, 1 tot en met 3").FillAsync("3");
        await Expect(page.Locator("#summary")).ToContainTextAsync("https://example.org");
        await Site.FitsAsync(page);

        Dictionary<string, byte[]> svg = await SaveAllAsync(page, "Alle 3 als SVG");
        CollectionAssert.AreEqual(new[] { "Café.svg", "a-b; -c.svg", "café-2.svg" }, svg.Keys.ToArray());
        Assert.Contains(first, Encoding.UTF8.GetString(svg["Café.svg"]));
        await page.Locator("#csv-name").SelectOptionAsync("Genummerd");
        Dictionary<string, byte[]> png = await SaveAllAsync(page, "Alle 3 als PNG");
        CollectionAssert.AreEqual(new[] { "qr-0001.png", "qr-0002.png", "qr-0003.png" }, png.Keys.ToArray());
        Assert.IsTrue(png.Values.All(image => image[1] == 'P'));
        Assert.IsEmpty(problems, string.Join("\n", problems));

        await page.GetByLabel("Soort").SelectOptionAsync("text");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als SVG" })).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("lijst.xlsx", "PK", "Bewaar het eerst als CSV")]
    [DataRow("leeg.csv", "\n\n", "Er staat niets in dit bestand.")]
    public async Task Says_what_is_wrong_with_a_csv(string name, string content, string message)
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        await ChooseAsync(page, name, Encoding.UTF8.GetBytes(content));
        await Expect(page.Locator("#problem")).ToContainTextAsync(message);
        await Expect(page.Locator("#made")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task A_csv_has_a_thousand_rows_at_most_and_may_lack_names()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        string rows = string.Join('\n', Enumerable.Range(1, 1000).Select(i => $"https://example.com/{i}"));
        await ChooseAsync(page, "lijst.csv", Encoding.UTF8.GetBytes(rows));
        await Expect(page.GetByLabel("De eerste rij bevat kolomnamen")).Not.ToBeCheckedAsync();
        Assert.HasCount(1000, await SaveAllAsync(page, "Alle 1.000 als SVG"));
        await ChooseAsync(page, "lijst.csv", Encoding.UTF8.GetBytes(rows + "\nhttps://example.com/1001"));
        await Expect(page.Locator("#problem")).ToContainTextAsync("1.001 rijen, en het kunnen er hoogstens 1.000");
    }

    private static async Task ChooseAsync(IPage page, string name, byte[] content)
    {
        await page.GetByLabel("Soort").SelectOptionAsync("csv");
        await page.GetByLabel("CSV-bestand").SetInputFilesAsync(new FilePayload { Name = name, MimeType = "text/csv", Buffer = content });
    }

    /// <summary>The files in the zip, in order; reading one checks its checksum.</summary>
    private static async Task<Dictionary<string, byte[]>> SaveAllAsync(IPage page, string button)
    {
        IDownload saved = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = button }).ClickAsync());
        Assert.AreEqual("qr-codes.zip", saved.SuggestedFilename);
        using ZipArchive zip = ZipFile.OpenRead(await saved.PathAsync());
        Dictionary<string, byte[]> files = [];
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            using MemoryStream content = new();
            using Stream stream = entry.Open();
            await stream.CopyToAsync(content);
            files.Add(entry.FullName, content.ToArray());
        }

        return files;
    }

    [TestMethod]
    public async Task The_story_finds_a_letter_and_explains_the_parts()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Link of tekst" }).FillAsync("aé");

        await page.GetByLabel("Welk teken").FillAsync("0");
        await Expect(page.Locator("#letter-text")).ToHaveTextAsync("Dit is nummer 97. In nullen en enen: 01100001.");
        await page.GetByLabel("Welk teken").FillAsync("1");
        await Expect(page.Locator("#letter")).ToHaveTextAsync("é");
        await Expect(page.Locator("#bits i")).ToHaveCountAsync(16);

        await page.GetByRole(AriaRole.Button, new() { Name = "Richtpunt" }).ClickAsync();
        await Expect(page.Locator("[data-explains=align]")).ToContainTextAsync("zo klein dat hij er geen nodig heeft");
        await Expect(page.Locator("[data-explains=find]")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task The_story_calculates_what_a_stain_costs()
    {
        IPage page = await Site.OpenAsync("gereedschap/qr-code");
        ILocator verdict = page.Locator("#stain-text");
        // What Razor wrote for a visitor without JavaScript is what the script calculates.
        await Expect(verdict).ToHaveTextAsync("De vlek raakt 6 van de 44 bytes. De reserve herstelt er hoogstens 8. De rekensom komt uit: de tekst is terug te halen.");
        await Expect(page.Locator("[data-level=L]")).ToContainTextAsync("te weinig reserve");

        await page.GetByLabel("Grootte van de vlek").FillAsync("30");
        await Expect(page.Locator("[data-level=M]")).ToContainTextAsync("te weinig reserve");
        await page.Locator("[data-level=H]").ClickAsync();
        await Expect(verdict).ToContainTextAsync("verdeeld over 2 blokken");
        await Expect(verdict).ToContainTextAsync("De rekensom komt uit");

        await page.Locator("#stained").ClickAsync(new() { Position = new() { X = 60, Y = 60 } });
        await Expect(verdict).ToContainTextAsync("hoekvierkant");
        await page.GetByRole(AriaRole.Button, new() { Name = "Midden" }).ClickAsync();
        await Expect(verdict).Not.ToContainTextAsync("hoekvierkant");
    }

    private static async Task<string> DrawnAsync(IPage page) => (await page.Locator("#code-dark").GetAttributeAsync("d"))!;
}
