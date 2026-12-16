using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Koken.E2E.Tests;

/// <summary>What a visitor does: find a recipe, reckon it for the people at the table, tick off what is out.</summary>
[TestClass]
public sealed class CookingTests
{
    private static ILocator Cards(IPage page) => page.Locator(".recipe-card");

    [TestMethod]
    public async Task SearchingOnAnIngredientAndBack()
    {
        IPage page = await Site.OpenAsync();
        ILocator search = page.GetByLabel("Zoek op recept of ingrediënt");
        await search.PressSequentiallyAsync("aardappelen");
        await Expect(page.GetByText(new Regex("^\\d+ recepten met aardappelen$"))).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("zoek=aardappelen"));
        int found = await Cards(page).CountAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Diner", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("categorie=diner"));
        await Expect(Cards(page)).Not.ToHaveCountAsync(found);

        await Cards(page).Filter(new() { HasText = "Boerenkoolstamppot" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Boerenkoolstamppot");
        await page.GoBackAsync();
        await Expect(search).ToHaveValueAsync("aardappelen");

        await search.FillAsync("pastinaak");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alle recepten tonen" }).ClickAsync();
        await Expect(search).ToHaveValueAsync("");
        await Expect(page).ToHaveURLAsync(Site.BaseUrl + "/");
    }

    [TestMethod]
    public async Task ALabelOfARecipeFindsTheOthers()
    {
        IPage page = await Site.OpenAsync("recepten/boerenkoolstamppot");
        await page.GetByRole(AriaRole.Link, new() { Name = "hoofdgerecht" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "hoofdgerecht" })).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Cards(page).Filter(new() { HasText = "Boerenkoolstamppot" })).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task ServingsAndTicksSurviveAReload()
    {
        IPage page = await Site.OpenAsync("recepten/boerenkoolstamppot");
        await page.GetByRole(AriaRole.Button, new() { Name = "Meer personen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Meer personen" }).ClickAsync();
        await Expect(page.GetByText("Voor 6 personen, omgerekend van 4")).ToBeVisibleAsync();
        ILocator potatoes = page.GetByRole(AriaRole.Checkbox, new() { Name = "1,8 kg aardappelen" });
        await potatoes.CheckAsync();
        await Expect(page.GetByText(new Regex("^1 van \\d+ klaargelegd$"))).ToBeVisibleAsync();

        await page.ReloadAsync();
        await Expect(potatoes).ToBeCheckedAsync();
        await Expect(page.GetByText("Voor 6 personen, omgerekend van 4")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Vinkjes wissen" }).ClickAsync();
        await Expect(potatoes).Not.ToBeCheckedAsync();
    }

    [TestMethod]
    public async Task NothingIsBlockedOrFailsOnAnyPage()
    {
        IPage page = await Site.OpenAsync();
        List<string> errors = [];
        page.Console += (_, message) =>
        {
            // The SDK's hot reload asks for its settings in a Debug build; a published site does not have it.
            if (message.Type == "error" && !message.Location.Contains("/_framework/dotnet-browser-tools/"))
            {
                errors.Add($"{page.Url}: {message.Text} ({message.Location})");
            }
        };
        page.PageError += (_, error) => errors.Add($"{page.Url}: {error}");
        foreach (string path in new[] { "", "recepten/boerenkoolstamppot", "beheer" })
        {
            await page.GotoAsync($"{Site.BaseUrl}/{path}");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
            await Site.FitsAsync(page);
        }

        // Not AreEqual: that cuts the messages short.
        Assert.IsTrue(errors.Count == 0, string.Join('\n', errors));
        await page.GotoAsync($"{Site.BaseUrl}/recepten/bestaat-niet");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Dit recept is er niet");
    }
}
