using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class ColourTests
{
    [TestMethod]
    [DataRow("#ffffff", "#2b5fae", "6,26 : 1", "Genoeg voor gewone tekst (AA).")]
    [DataRow("#000", "#fff", "21 : 1", "Ook genoeg voor de strenge norm (AAA).")]
    // The two greys on either side of the limit of 4,5.
    [DataRow("#767676", "#fff", "4,54 : 1", "Genoeg voor gewone tekst (AA).")]
    [DataRow("#777777", "#fff", "4,47 : 1", "Alleen genoeg voor grote tekst en knoppen.")]
    [DataRow("#ff0", "#fff", "1,07 : 1", "Te weinig contrast.")]
    public async Task Measures_the_contrast(string text, string background, string ratio, string verdict)
    {
        IPage page = await Site.OpenAsync("gereedschap/kleur");
        await page.Locator("#text").FillAsync(text);
        await page.Locator("#background").FillAsync(background);
        await Expect(page.Locator("#ratio")).ToHaveTextAsync(ratio);
        await Expect(page.Locator("#verdict")).ToHaveTextAsync(verdict);
    }

    [TestMethod]
    [DataRow("2B5FAE", "#2b5fae", "rgb(43 95 174)", "hsl(216 60% 43%)")]
    [DataRow("#25a", "#2255aa", "rgb(34 85 170)", "hsl(218 67% 40%)")]
    [DataRow("rgb(255, 0, 128)", "#ff0080", "rgb(255 0 128)", "hsl(330 100% 50%)")]
    [DataRow("hsl(120 100% 25%)", "#008000", "rgb(0 128 0)", "hsl(120 100% 25%)")]
    public async Task Reads_and_writes_every_notation(string typed, string hex, string rgb, string hsl)
    {
        IPage page = await Site.OpenAsync("gereedschap/kleur");
        await page.Locator("#background").FillAsync(typed);
        await Expect(page.Locator("#background-hex")).ToHaveTextAsync(hex);
        await Expect(page.Locator("#background-rgb")).ToHaveTextAsync(rgb);
        await Expect(page.Locator("#background-hsl")).ToHaveTextAsync(hsl);
        await Expect(page.Locator("#background-picker")).ToHaveValueAsync(hex);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("blauw")]
    [DataRow("#12345")]
    [DataRow("rgb(300 0 0)")]
    public async Task Names_the_field_that_holds_no_colour(string typed)
    {
        IPage page = await Site.OpenAsync("gereedschap/kleur");
        await page.Locator("#text").FillAsync(typed);
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Tekst: dit is geen kleur");
        await Expect(page.Locator("#ratio")).ToBeHiddenAsync();

        await page.Locator("#text").FillAsync("#fff");
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeEmptyAsync();
        await Expect(page.Locator("#ratio")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task The_picker_and_the_swap_work()
    {
        IPage page = await Site.OpenAsync("gereedschap/kleur");
        await page.Locator("#text-picker").FillAsync("#ffff00");
        await Expect(page.Locator("#text")).ToHaveValueAsync("#ffff00");
        await page.GetByRole(AriaRole.Button, new() { Name = "Wissel om" }).ClickAsync();
        await Expect(page.Locator("#text")).ToHaveValueAsync("#2b5fae");
        await Expect(page.Locator("#background-hex")).ToHaveTextAsync("#ffff00");
    }

    [TestMethod]
    public async Task The_torches_make_the_code_and_the_grey_text_its_contrast()
    {
        IPage page = await Site.OpenAsync("gereedschap/kleur");
        await Expect(page.Locator(".specimen")).ToHaveTextAsync("#2b5fae");
        await page.Locator("#torch-red").FillAsync("255");
        await Expect(page.Locator(".specimen")).ToHaveTextAsync("#ff5fae");
        await page.GetByRole(AriaRole.Button, new() { Name = "Rood en groen" }).ClickAsync();
        await Expect(page.Locator("#mix-text")).ToContainTextAsync("#ffff00");
        await Expect(page.Locator("#own-weight")).ToContainTextAsync("93%");

        await page.Locator("#lightness").FillAsync("200");
        await Expect(page.Locator("#sheet-text")).ToContainTextAsync("Te weinig contrast.");
        await page.Locator("#lightness").FillAsync("0");
        await Expect(page.Locator("#sheet-text")).ToContainTextAsync("contrast van 21.");
    }
}
