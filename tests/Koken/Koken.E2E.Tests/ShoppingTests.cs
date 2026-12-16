using System.Text.RegularExpressions;
using Microsoft.Playwright;
using ZXing;
using ZXing.Common;
using static Microsoft.Playwright.Assertions;

namespace Koken.E2E.Tests;

/// <summary>The shopping list, on one phone and from one phone to the other.</summary>
[TestClass]
public sealed class ShoppingTests
{
    internal static ILocator Thing(IPage page, string name) => page.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });

    /// <summary>Puts a recipe on the list through its own page.</summary>
    internal static async Task AddRecipeAsync(IPage page, string slug, string baseUrl)
    {
        await page.GotoAsync($"{baseUrl}/recepten/{slug}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Op de boodschappenlijst" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Zet \\d+ ding") }).ClickAsync();
        await Expect(page.GetByText("Op de lijst gezet.")).ToBeVisibleAsync();
    }

    internal static async Task TypeAsync(IPage page, string text)
    {
        await page.GetByLabel("Iets toevoegen").FillAsync(text);
        await page.GetByLabel("Iets toevoegen").PressAsync("Enter");
        await Expect(page.GetByLabel("Iets toevoegen")).ToHaveValueAsync("");
    }

    [TestMethod]
    public async Task FromTwoRecipesToTheCart()
    {
        IPage page = await Site.OpenAsync("recepten/boerenkoolstamppot");
        // What is laid out already does not have to be bought.
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "50 g boter" }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Op de boodschappenlijst" }).ClickAsync();
        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.GetByRole(AriaRole.Checkbox, new() { Name = "50 g boter" })).Not.ToBeCheckedAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Meer personen" }).ClickAsync();
        await dialog.GetByLabel("Wanneer eten we dit?").SelectOptionAsync(new SelectOptionValue { Label = "Morgen" });
        await dialog.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Zet 5 dingen") }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.GetByLabel("nog 5 dingen te halen")).ToBeVisibleAsync();

        await AddRecipeAsync(page, "spaanse-tortilla", Site.BaseUrl);
        await page.GetByRole(AriaRole.Link, new() { Name = "Naar de boodschappen" }).ClickAsync();
        ILocator potatoes = page.Locator(".item").Filter(new() { HasText = "aardappelen" });
        await Expect(potatoes).ToContainTextAsync("Boerenkoolstamppot 1,5 kg");
        await Expect(potatoes).ToContainTextAsync("Spaanse tortilla");
        await Site.FitsAsync(page);

        await TypeAsync(page, "2 l melk");
        await TypeAsync(page, "batterijen");
        await Expect(page.Locator(".item").Filter(new() { HasText = "melk" })).ToContainTextAsync("zelf toegevoegd 2 l");
        await potatoes.GetByRole(AriaRole.Checkbox).CheckAsync();
        await Thing(page, "batterijen").CheckAsync();
        await Expect(page.GetByText(new Regex("^2 van \\d+ in de kar$"))).ToBeVisibleAsync();

        // For more people the potatoes no longer are enough; the batteries are.
        await page.ReloadAsync();
        await Expect(potatoes.GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();
        await page.Locator(".meals li").Filter(new() { HasText = "Boerenkool" }).GetByRole(AriaRole.Button, new() { Name = "Meer personen" }).ClickAsync();
        await Expect(potatoes.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
        await Expect(Thing(page, "batterijen")).ToBeCheckedAsync();

        await potatoes.GetByRole(AriaRole.Link, new() { Name = "Boerenkoolstamppot" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Boerenkoolstamppot");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terug naar de boodschappen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Boerenkoolstamppot van de lijst halen" }).ClickAsync();
        await Expect(potatoes).Not.ToContainTextAsync("Boerenkoolstamppot");
    }

    [TestMethod]
    public async Task WhatIsTypedWhileTheUnitsStillLoadIsUnderstoodAndKept()
    {
        IPage page = await Site.OpenAsync();
        TaskCompletionSource units = new();
        await page.RouteAsync("**/api/units", async route => { await units.Task; await route.ContinueAsync(); });
        await page.GotoAsync(Site.BaseUrl + "/lijst");
        await TypeAsync(page, "2 l melk");
        await TypeAsync(page, "1 l melk");
        await TypeAsync(page, "batterijen");
        units.SetResult();
        // Added up, so understood; and none of the three got lost.
        await Expect(Thing(page, "3 l melk")).ToBeVisibleAsync();
        await Expect(Thing(page, "batterijen")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AListThatIsOverAsksWhatToDo()
    {
        IPage page = await Site.OpenAsync("lijst");
        await TypeAsync(page, "brood");
        // On the page is also stored.
        await Expect(Thing(page, "brood")).ToBeVisibleAsync();
        await page.EvaluateAsync("""
            () => { const list = JSON.parse(localStorage['koken.boodschappen.v1']); list.validUntil = '2026-01-01'; localStorage['koken.boodschappen.v1'] = JSON.stringify(list); }
            """);
        await page.ReloadAsync();
        await Expect(page.GetByText("Er staat nog 1 ding op.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nog een week bewaren" }).ClickAsync();
        await Expect(Thing(page, "brood")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TwoTabsKeepOneList()
    {
        IPage first = await Site.OpenAsync("lijst");
        IPage second = await first.Context.NewPageAsync();
        await second.GotoAsync(Site.BaseUrl + "/lijst");
        await TypeAsync(first, "brood");
        await Expect(Thing(second, "brood")).ToBeVisibleAsync();
        await TypeAsync(second, "kaas");
        await Expect(Thing(first, "kaas")).ToBeVisibleAsync();
        await Expect(Thing(first, "brood")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheCodeOnOnePhoneIsTheListOnTheOther()
    {
        IPage mine = await Site.OpenAsync();
        await AddRecipeAsync(mine, "boerenkoolstamppot", Site.BaseUrl);
        await mine.GotoAsync(Site.BaseUrl + "/lijst");
        await TypeAsync(mine, "batterijen");
        await Thing(mine, "batterijen").CheckAsync();
        await mine.GetByRole(AriaRole.Link, new() { Name = "Delen", Exact = true }).ClickAsync();
        string link = await ScanAsync(mine);
        StringAssert.StartsWith(link, Site.BaseUrl + "/lijst/ontvangen#");

        IPage yours = await Site.OpenAsync("lijst");
        await TypeAsync(yours, "kaas");
        await Expect(Thing(yours, "kaas")).ToBeVisibleAsync();
        List<string> asked = [];
        yours.Request += (_, request) => asked.Add(request.Url);
        await yours.GotoAsync(link);
        await Expect(yours.GetByText("Voor Boerenkoolstamppot.")).ToBeVisibleAsync();
        await yours.GetByRole(AriaRole.Button, new() { Name = "Bij mijn lijst voegen" }).ClickAsync();
        await Expect(yours).ToHaveURLAsync(Site.BaseUrl + "/lijst");
        await Expect(Thing(yours, "kaas")).ToBeVisibleAsync();
        await Expect(Thing(yours, "batterijen")).ToBeCheckedAsync();
        await Expect(Thing(yours, "1,2 kg aardappelen")).ToBeVisibleAsync();

        await yours.GotoAsync(Site.BaseUrl + "/lijst/ontvangen#onzin");
        await Expect(yours.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Deze code kan ik niet lezen");
    }

    /// <summary>Reads the QR code on the page the way a camera does: from its black and white squares.</summary>
    private static async Task<string> ScanAsync(IPage page)
    {
        ILocator qr = page.GetByRole(AriaRole.Img, new() { Name = "QR-code met je boodschappenlijst" });
        await Expect(qr).ToBeVisibleAsync();
        int size = await qr.EvaluateAsync<int>("e => e.viewBox.baseVal.width");
        const int Scale = 4;
        int width = size * Scale;
        // Drawn by the browser itself, so the path is tested too.
        int[] dark = await qr.EvaluateAsync<int[]>("""
            async (svg, width) => {
              const copy = svg.cloneNode(true); copy.setAttribute('width', width); copy.setAttribute('height', width); copy.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
              const image = new Image(); image.src = 'data:image/svg+xml,' + encodeURIComponent(copy.outerHTML); await image.decode();
              const canvas = document.createElement('canvas'); canvas.width = canvas.height = width;
              const context = canvas.getContext('2d'); context.drawImage(image, 0, 0);
              const pixels = context.getImageData(0, 0, width, width).data, dark = [];
              for (let i = 0; i < width * width; i++) if (pixels[i * 4] < 128) dark.push(i);
              return dark;
            }
            """, width);
        byte[] light = new byte[width * width];
        Array.Fill(light, (byte)255);
        foreach (int pixel in dark)
        {
            light[pixel] = 0;
        }

        // PURE_BARCODE: the picture is the code and nothing else. Without it ZXing first looks for the code, as in a
        // photo, and now and then takes a few squares of a good code for a corner.
        Result? read = new ZXing.QrCode.QRCodeReader().decode(
            new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(light, width, width, RGBLuminanceSource.BitmapFormat.Gray8))),
            new Dictionary<DecodeHintType, object> { [DecodeHintType.PURE_BARCODE] = true });
        Assert.IsNotNull(read, "De QR-code is niet te lezen.");
        return read.Text;
    }
}
