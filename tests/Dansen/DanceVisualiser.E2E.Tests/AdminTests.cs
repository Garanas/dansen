using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace DanceVisualiser.E2E.Tests;

/// <summary>Beheer's screens, each at its own address.</summary>
[TestClass]
public sealed class AdminTests
{
    [TestMethod]
    public async Task ANewCourseOffersItsFirstLessonWithADateAndFigures()
    {
        IPage page = await Site.AdminAsync("lessen");
        await page.GetByRole(AriaRole.Button, new() { Name = "Nieuwe cursus" }).ClickAsync();
        await Site.Field(page, "Naam").FillAsync("Salsa voor gevorderden");
        await page.GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();

        // The course has no lessons yet: it offers the first one, with today's date already filled in.
        ILocator course = page.Locator("article.course").Filter(new() { HasText = "Salsa voor gevorderden" });
        await course.GetByRole(AriaRole.Button, new() { Name = "Eerste les toevoegen" }).ClickAsync();
        await Site.Field(page, "Datum").FillAsync("2026-12-10");
        await Site.Field(page, "Titel").FillAsync("Draaien");
        await course.Locator(".figure-picks label").Filter(new() { HasText = "Rechtsdraai" }).GetByRole(AriaRole.Checkbox).CheckAsync();
        await course.GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();

        ILocator lesson = course.Locator(".lesson-admin").Filter(new() { HasText = "Les 1: Draaien" });
        await lesson.GetByText("(do 10 dec)").WaitForAsync();
        await lesson.GetByText("Rechtsdraai").WaitForAsync();
    }

    [TestMethod]
    public async Task AConceptMomentIsOnlyInTheAdministratorsDiary()
    {
        IPage page = await Site.AdminAsync("dagboek");
        await Site.Field(page, "Titel").FillAsync("Een avond die nog niet af is");
        await page.GetByText("Concept: nog niet zichtbaar voor bezoekers").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();
        ILocator listed = page.Locator(".admin-moments li").Filter(new() { HasText = "Een avond die nog niet af is" });
        await listed.GetByText("concept").WaitForAsync();

        // The administrator's diary shows it, marked; a visitor's does not.
        await page.GotoAsync(Site.BaseUrl + "/dagboek");
        await page.Locator(".entry").Filter(new() { HasText = "Een avond die nog niet af is" }).GetByText("concept").WaitForAsync();

        IPage visitor = await Site.OpenAsync("dagboek");
        await visitor.GetByRole(AriaRole.Heading, new() { Name = "Mijn dansdagboek" }).WaitForAsync();
        await visitor.Locator(".entry").First.WaitForAsync();
        await Expect(visitor.GetByText("Een avond die nog niet af is")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task OldAddressesGoOnToTheirScreen()
    {
        IPage page = await Site.AdminAsync("plekken");
        await page.GotoAsync(Site.BaseUrl + "/beheer?deel=tips&les=1");
        await page.WaitForURLAsync("**/beheer/tips?les=1");
        await page.GetByRole(AriaRole.Heading, new() { Name = "Tips", Exact = true }).WaitForAsync();

        await page.GotoAsync(Site.BaseUrl + "/beheer");
        await page.Locator("a.admin-part").Filter(new() { HasText = "Muziek" }).ClickAsync();
        await page.WaitForURLAsync("**/beheer/muziek");
    }
}
