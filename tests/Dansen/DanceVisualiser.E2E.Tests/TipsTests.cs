using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace DanceVisualiser.E2E.Tests;

/// <summary>Tips and quotes as the administrator writes them and a visitor reads them: a person, a quote added
/// from under a lesson, the overview at /tips, the lesson's page, and a moment that links the same quote.</summary>
[TestClass]
public sealed class TipsTests
{
    private const string Quote = "Voel de 1 voordat je stapt.";

    [TestMethod]
    public async Task AQuoteFromAPersonShowsWithItsLessonItsMomentAndInTheOverview()
    {
        IPage page = await Site.AdminAsync();

        // "Tip toevoegen" under a lesson opens Beheer > Tips for that lesson.
        await page.Locator(".lesson-admin").Filter(new() { HasText = "Les 1: Basis en zijwaarts" })
            .GetByRole(AriaRole.Link, new() { Name = "Tip toevoegen" }).ClickAsync();
        await page.GetByText("Komt bij les 1: Basis en zijwaarts").WaitForAsync();

        await page.GetByLabel("Naam").FillAsync("Rosa");
        await page.GetByLabel("Rol").FillAsync("docent");
        await page.GetByRole(AriaRole.Button, new() { Name = "Persoon toevoegen" }).ClickAsync();
        await page.Locator(".admin-moments li").Filter(new() { HasText = "Rosa" }).WaitForAsync();

        await Site.Field(page, "Soort").SelectOptionAsync("quote");
        await Site.Field(page, "Van").SelectOptionAsync(new SelectOptionValue { Label = "Rosa (docent)" });
        await page.GetByLabel("Quote, zoals het gezegd werd").FillAsync(Quote);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tip toevoegen" }).ClickAsync();
        ILocator saved = page.Locator(".admin-tip").Filter(new() { HasText = Quote });
        await saved.GetByText("Bij les 1 van Salsa LA beginners 1").WaitForAsync();

        // The overview: the quote, who said it, and a link to its lesson.
        IPage visitor = await Site.OpenAsync("tips?soort=quote");
        ILocator item = visitor.Locator(".tip").Filter(new() { HasText = Quote });
        await item.GetByText("Rosa, docent").WaitForAsync();
        await item.GetByRole(AriaRole.Link).ClickAsync();
        await visitor.GetByRole(AriaRole.Heading, new() { Name = "Basis en zijwaarts" }).WaitForAsync();
        await visitor.Locator(".lesson-tips .tip").Filter(new() { HasText = Quote }).WaitForAsync();

        // A moment ticks the same quote.
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Onderdeel" }).GetByRole(AriaRole.Link, new() { Name = "Dagboek" }).ClickAsync();
        await page.Locator(".admin-moments li").Filter(new() { HasText = "Mijn eerste salsafeest" })
            .GetByRole(AriaRole.Button, new() { Name = "Aanpassen" }).ClickAsync();
        await page.Locator(".tip-picks label").Filter(new() { HasText = Quote }).GetByRole(AriaRole.Checkbox).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Nieuw moment" }).WaitForAsync();

        await visitor.GotoAsync(Site.BaseUrl + "/dagboek/2026-12-05-mijn-eerste-salsafeest");
        ILocator inMoment = visitor.Locator("section[aria-labelledby=tips-van-deze-dag] .tip").Filter(new() { HasText = Quote });
        await inMoment.GetByText("Rosa, docent").WaitForAsync();
    }

    [TestMethod]
    public async Task TheOverviewFiltersByDance()
    {
        IPage page = await Site.OpenAsync("tips");
        await page.GetByRole(AriaRole.Heading, new() { Name = "Wat ik meekreeg" }).WaitForAsync();
        await page.GetByText("Houd de box klein").WaitForAsync();

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Dans" }).GetByRole(AriaRole.Link, new() { Name = "Salsa LA" }).ClickAsync();
        await page.WaitForURLAsync("**/tips?dans=salsa-la");
        await page.GetByText("Stap klein: de voet landt onder je heup").WaitForAsync();
        await Expect(page.GetByText("Houd de box klein")).ToHaveCountAsync(0);
    }
}
