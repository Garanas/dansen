using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Koken.E2E.Tests;

/// <summary>Writing recipes in Beheer. What is typed must never get lost.</summary>
[TestClass]
public sealed class WritingTests
{
    private static ILocator Title(IPage page) => page.GetByLabel("Naam", new() { Exact = true });

    private static ILocator Save(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Opslaan" });

    [TestMethod]
    public async Task AFormOpenedWhileTheDataStillLoadsStaysOpen()
    {
        IPage page = await Site.AdminAsync();
        // A slow line: the recipes and the units come only when the test lets them through.
        TaskCompletionSource recipes = new(), units = new();
        await page.RouteAsync("**/api/recipes", async route => { await recipes.Task; await route.ContinueAsync(); });
        await page.RouteAsync("**/api/units", async route => { await units.Task; await route.ContinueAsync(); });
        await page.ReloadAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ingrediënten en eenheden" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Recepten", Exact = true }).Last.ClickAsync();
        await page.EvaluateAsync("Blazor.navigateTo('beheer/recepten/nieuw')");
        await Expect(page).ToHaveURLAsync(new Regex("nieuw$"));
        await Expect(page.GetByText("Laden…")).ToBeVisibleAsync();
        await Expect(Title(page)).ToHaveCountAsync(0);

        recipes.SetResult();
        await Expect(page.GetByText("Laden…")).ToBeVisibleAsync();
        units.SetResult();
        await Title(page).FillAsync("Langzame soep");
        await page.GetByLabel("Stap 1", new() { Exact = true }).FillAsync("Wacht.");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(Title(page)).ToHaveValueAsync("Langzame soep");
        await Expect(page.GetByLabel("Stap 1", new() { Exact = true })).ToHaveValueAsync("Wacht.");
    }

    [TestMethod]
    public async Task ANewRecipeWithANewIngredientAndAPhoto()
    {
        IPage page = await Site.AdminAsync("beheer/recepten/nieuw");
        await Title(page).FillAsync("Pastinaaksoep");
        await page.GetByLabel("Categorie").SelectOptionAsync("lunch");
        await page.GetByRole(AriaRole.Button, new() { Name = "voorgerecht" }).ClickAsync();
        await page.GetByLabel("Nieuw label").FillAsync("Winter");
        await page.GetByLabel("Nieuw label").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "winter", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");

        await page.GetByLabel("Hoeveelheid van ingrediënt 1").FillAsync("1,5");
        await page.GetByLabel("Eenheid van ingrediënt 1").SelectOptionAsync(new SelectOptionValue { Label = "kg" });
        await page.GetByLabel("Naam van ingrediënt 1").FillAsync("pastinaak");
        await page.GetByLabel("Waar ligt het in de winkel?").SelectOptionAsync("Groente & fruit");
        await page.GetByLabel("Naam van ingrediënt 2").FillAsync("zout");
        await page.GetByLabel("Stap 1", new() { Exact = true }).FillAsync("Kook alles gaar.");

        byte[] photo = await page.ScreenshotAsync(new() { Type = ScreenshotType.Png });
        await page.GetByLabel("Hoofdfoto kiezen").SetInputFilesAsync(new FilePayload { Name = "soep.png", MimeType = "image/png", Buffer = photo });
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Foto weghalen" })).ToBeVisibleAsync();

        await Save(page).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("beheer/recepten/\\d+$"));
        await Expect(page.GetByText("Opgeslagen")).ToBeVisibleAsync();
        await Site.FitsAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Bekijken" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Pastinaaksoep");
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "1,5 kg pastinaak" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Img, new() { Name = "Pastinaaksoep" })).ToHaveJSPropertyAsync("complete", true);
        Assert.IsTrue(await page.GetByRole(AriaRole.Img, new() { Name = "Pastinaaksoep" }).EvaluateAsync<int>("i => i.naturalWidth") > 0);

        // Found at once, without a reload; and gone once it is deleted.
        await page.GetByRole(AriaRole.Link, new() { Name = "winter" }).ClickAsync();
        await Expect(page.Locator(".recipe-card")).ToHaveCountAsync(1);
        await page.GoBackAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Wijzigen" }).ClickAsync();
        page.Dialog += (_, dialog) => dialog.AcceptAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Verwijderen", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("beheer$"));
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Pastinaaksoep", Exact = true })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ASessionThatEndsDoesNotTakeTheTextWithIt()
    {
        IPage page = await Site.AdminAsync("beheer/recepten/nieuw");
        await Title(page).FillAsync("Bijna kwijt");
        await page.Context.ClearCookiesAsync();
        await Save(page).ClickAsync();
        await Expect(page.GetByText("Je bent niet meer ingelogd")).ToBeVisibleAsync();
        await Site.SignInAsync(page);
        await Expect(Title(page)).ToHaveValueAsync("Bijna kwijt");
    }

    [TestMethod]
    public async Task LeavingAnUnsavedRecipeAsksFirst()
    {
        IPage page = await Site.AdminAsync("beheer/recepten/nieuw");
        await Title(page).FillAsync("Half af");
        List<string> questions = [];
        page.Dialog += (_, dialog) =>
        {
            questions.Add(dialog.Message);
            _ = questions.Count == 1 ? dialog.DismissAsync() : dialog.AcceptAsync();
        };
        ILocator ingredients = page.GetByRole(AriaRole.Link, new() { Name = "Ingrediënten en eenheden" });
        await ingredients.ClickAsync();
        await Expect(Title(page)).ToHaveValueAsync("Half af");
        await ingredients.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Ingrediënten en eenheden");
        Assert.AreEqual(2, questions.Count);
    }

    [TestMethod]
    public async Task UnitsAndIngredients()
    {
        IPage page = await Site.AdminAsync("beheer/ingredienten");
        await page.GetByLabel("Nieuwe eenheid").FillAsync("bosje");
        await page.GetByLabel("Nieuwe eenheid").PressAsync("Enter");
        ILocator plural = page.GetByLabel("Meervoud van bosje");
        await plural.FillAsync("bosjes");
        // Reloading before it is saved would lose it.
        await page.RunAndWaitForResponseAsync(() => plural.BlurAsync(), r => r.Request.Method == "PUT" && r.Ok);
        await page.ReloadAsync();
        await Expect(plural).ToHaveValueAsync("bosjes");
        await Site.FitsAsync(page);

        // Still in a recipe: refused, with the reason.
        await page.GetByRole(AriaRole.Button, new() { Name = "aardappel verwijderen" }).ClickAsync();
        await Expect(page.GetByText("wordt nog gebruikt")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "bosje verwijderen" }).ClickAsync();
        await Expect(plural).ToHaveCountAsync(0);
        await Expect(page.GetByText("wordt nog gebruikt")).ToHaveCountAsync(0);
    }
}
