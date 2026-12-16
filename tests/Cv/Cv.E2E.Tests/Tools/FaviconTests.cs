using System.Buffers.Binary;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class FaviconTests
{
    private const string WideSvg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 200 100'><rect width='200' height='100' fill='#f00'/></svg>";

    [TestMethod]
    public async Task Writes_an_ico_that_reads_back_byte_for_byte()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("breed.svg", WideSvg));
        await page.GetByRole(AriaRole.Button, new() { Name = "Voor een Windows-programma" }).ClickAsync();
        await Expect(page.Locator("#ico-size")).ToContainTextAsync("5 formaten");

        (string name, byte[] file) = await SaveAsync(page, "Bewaar favicon.ico");
        Assert.AreEqual("favicon.ico", name);
        Dictionary<int, byte[]> drawings = ReadIco(file);
        CollectionAssert.AreEqual(new[] { 16, 24, 32, 48, 256 }, drawings.Keys.ToArray());

        // Everything shows, so there is nothing above it. Cut square, it fills the corners.
        Assert.AreEqual(0, (await Images.PixelAsync(page, drawings[256], 128, 10))[3]);
        CollectionAssert.AreEqual(new[] { 255, 0, 0, 255 }, await Images.PixelAsync(page, drawings[256], 128, 128));
        await page.GetByLabel("Als het niet vierkant is").SelectOptionAsync("crop");
        await ReadyAsync(page);
        (_, file) = await SaveAsync(page, "Bewaar favicon.ico");
        CollectionAssert.AreEqual(new[] { 255, 0, 0, 255 }, await Images.PixelAsync(page, ReadIco(file)[256], 1, 1));
    }

    [TestMethod]
    public async Task The_zip_holds_all_a_site_needs()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("breed.svg", WideSvg));
        await page.GetByLabel("Naam van je site").FillAsync("Jip & \"co\"");
        await page.GetByLabel("Achtergrond op een iPhone").FillAsync("#00ff00");
        await Expect(page.Locator(".tab-name").First).ToHaveTextAsync("Jip & \"co\"");
        await Expect(page.Locator("#html-lines")).ToContainTextAsync("<link rel=\"icon\" href=\"/icon.svg\" type=\"image/svg+xml\">");

        (_, byte[] zip) = await SaveAsync(page, "Alles voor je site, als zip");
        Dictionary<string, byte[]> files = Images.Unzip(zip);
        Assert.HasCount(3, ReadIco(files["favicon.ico"]));
        Assert.AreEqual(("png", 180, 180), Images.Measure(files["apple-touch-icon.png"]));
        Assert.AreEqual(("png", 192, 192), Images.Measure(files["icon-192.png"]));
        Assert.AreEqual(("png", 512, 512), Images.Measure(files["icon-512.png"]));
        Assert.AreEqual(WideSvg, Encoding.UTF8.GetString(files["icon.svg"]));
        Assert.AreEqual("Jip & \"co\"", System.Text.Json.JsonDocument.Parse(files["manifest.webmanifest"]).RootElement.GetProperty("name").GetString());
        CollectionAssert.AreEqual(new[] { 0, 255, 0, 255 }, await Images.PixelAsync(page, files["apple-touch-icon.png"], 2, 2));

        // A picture of pixels has no SVG to give.
        await ChooseAsync(page, Images.File("klein.bmp", Images.Bmp(20, 20)));
        await Expect(page.Locator("#note")).ToHaveTextAsync("Je plaatje is 20 × 20 pixels. Het formaat 48 is daarvan opgerekt en wordt wazig.");
        await Expect(page.Locator("#html-lines")).Not.ToContainTextAsync("svg");
        (_, zip) = await SaveAsync(page, "Alles voor je site, als zip");
        Assert.IsFalse(Images.Unzip(zip).ContainsKey("icon.svg"));
    }

    [TestMethod]
    public async Task Makes_an_icon_of_letters_or_an_emoji()
    {
        IPage page = await OpenAsync();
        await page.GetByLabel("Waarvan maak je het?").SelectOptionAsync("letters");
        ILocator letters = page.GetByLabel("Een of twee letters");

        await letters.FillAsync("");
        await Expect(page.Locator("#problem")).ToHaveTextAsync("Typ een of twee letters, of een emoji.");
        await Expect(page.Locator("#made")).ToBeHiddenAsync();
        await letters.FillAsync("Jip");
        await Expect(page.Locator("#problem")).ToContainTextAsync("Dit zijn 3 tekens.");

        // One sign to the eye, seven numbers to a computer.
        await letters.FillAsync("👨‍👩‍👧‍👦");
        await Expect(page.Locator("#problem")).ToBeEmptyAsync();
        await letters.FillAsync("W");
        await page.Locator("#background").FillAsync("#ff0000");
        await ReadyAsync(page);
        (_, byte[] file) = await SaveAsync(page, "Bewaar favicon.ico");
        byte[] drawing = ReadIco(file)[48];
        CollectionAssert.AreEqual(new[] { 255, 0, 0, 255 }, await Images.PixelAsync(page, drawing, 24, 3));
        Assert.AreEqual(0, (await Images.PixelAsync(page, drawing, 0, 0))[3], "De hoek hoort rond te zijn.");
    }

    [TestMethod]
    public async Task Says_what_is_wrong_and_recovers()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("stuk.svg", "<svg><g></svg>"));
        await Expect(page.Locator("#problem")).ToHaveTextAsync("In deze SVG zit een fout, waardoor hij niet te tekenen is.");
        await Expect(page.Locator("#made")).ToBeHiddenAsync();

        // Copied out of a web page: no xmlns.
        await ChooseAsync(page, Images.File("los.svg", WideSvg.Replace("xmlns='http://www.w3.org/2000/svg' ", "", StringComparison.Ordinal)));
        await Expect(page.Locator("#problem")).ToBeEmptyAsync();
        foreach (string size in new[] { "16", "32", "48" })
        {
            await page.GetByLabel(size, new() { Exact = true }).UncheckAsync();
        }

        await Expect(page.Locator("#problem")).ToHaveTextAsync("Kies minstens één formaat.");
        await page.GetByLabel("256", new() { Exact = true }).CheckAsync();
        await Expect(page.Locator("#ico-size")).ToContainTextAsync("1 formaat in één bestand");
        await Site.FitsAsync(page);
        await Expect(page.Locator("[data-part=size]")).ToHaveTextAsync("00 00");
        await Expect(page.Locator("[data-explains=size]")).ToContainTextAsync("Voor 256 is daarom afgesproken dat er een 0 staat.");
    }

    [TestMethod]
    public async Task The_story_reads_the_file_and_serves_the_customers()
    {
        IPage page = await OpenAsync();
        (_, byte[] file) = await SaveAsync(page, "Bewaar favicon.ico");
        string told = string.Join(' ', (await page.Locator(".specimen").InnerTextAsync()).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.AreEqual(string.Join(' ', file.Take(22).Select(b => b.ToString("x2"))), told);

        await page.GetByRole(AriaRole.Button, new() { Name = "Het bureaublad" }).ClickAsync();
        await Expect(page.Locator("#served")).ToHaveTextAsync("Gevraagd: maat 48. Die hangt er, en past precies.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Extra grote pictogrammen" }).ClickAsync();
        await Expect(page.Locator("#served")).ToContainTextAsync("Maat 48 wordt opgerekt");

        await Expect(page.Locator("#blur-text")).ToContainTextAsync("het gemiddelde van 256 oude");
        await page.GetByRole(AriaRole.Button, new() { Name = "Jouw icoon" }).ClickAsync();
        await page.Locator("#blur-size").FillAsync("5");
        await Expect(page.Locator("#blur-name")).ToHaveTextAsync("128 × 128");
        Assert.AreEqual(128, await page.Locator("#blurred canvas").EvaluateAsync<int>("canvas => canvas.width"));
    }

    /// <summary>The drawings by size, after checking everything the head and the labels say about them.</summary>
    private static Dictionary<int, byte[]> ReadIco(byte[] file)
    {
        int Short(int at) => BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));
        int Long(int at) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));
        Assert.AreEqual(0, Short(0));
        Assert.AreEqual(1, Short(2), "Een icoon is soort 1.");

        Dictionary<int, byte[]> drawings = [];
        int count = Short(4);
        int next = 6 + 16 * count;
        for (int label = 6; label < 6 + 16 * count; label += 16)
        {
            int size = file[label] == 0 ? 256 : file[label];
            Assert.AreEqual(file[label], file[label + 1]);
            Assert.AreEqual(0, Short(label + 2));
            Assert.AreEqual(1, Short(label + 4));
            Assert.AreEqual(32, Short(label + 6));
            Assert.AreEqual(next, Long(label + 12), "De tekeningen horen precies achter elkaar te staan.");
            drawings[size] = file.AsSpan(next, Long(label + 8)).ToArray();
            Assert.AreEqual(("png", size, size), Images.Measure(drawings[size]));
            next += Long(label + 8);
        }

        Assert.AreEqual(file.Length, next);
        return drawings;
    }

    /// <summary>The page, once its own example is drawn.</summary>
    private static async Task<IPage> OpenAsync()
    {
        IPage page = await Site.OpenAsync("gereedschap/ico");
        await ReadyAsync(page);
        return page;
    }

    private static Task ReadyAsync(IPage page) => Expect(page.Locator("#made")).ToHaveAttributeAsync("aria-busy", "false");

    private static async Task ChooseAsync(IPage page, FilePayload file)
    {
        await page.Locator("#file").SetInputFilesAsync(file);
        await ReadyAsync(page);
    }

    private static Task<(string Name, byte[] Bytes)> SaveAsync(IPage page, string button) =>
        Images.SaveAsync(page, page.GetByRole(AriaRole.Button, new() { Name = button }));
}
