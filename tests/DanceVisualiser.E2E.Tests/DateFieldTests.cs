using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using Microsoft.Playwright;

namespace DanceVisualiser.E2E.Tests;

/// <summary>The date fields of /beheer, typed in as a person does: one part at a time, with the keyboard.
/// Typing "03" over the day of 12-11-2026 makes the day "0" for a moment; the field must not lose month and
/// year over it (it did, when the app wrote the browser's empty value straight back).</summary>
[TestClass]
public sealed class DateFieldTests
{
    [TestMethod]
    public async Task TypingTheDayOfALessonKeepsMonthAndYear()
    {
        IPage page = await Site.AdminAsync();
        ILocator lesson = page.Locator(".lesson-admin").Filter(new() { HasText = "Les 2: Rechtsdraai" });
        await lesson.GetByRole(AriaRole.Button, new() { Name = "Aanpassen", Exact = true }).ClickAsync();

        ILocator date = page.GetByLabel("Datum");
        Assert.AreEqual("2026-11-12", await date.InputValueAsync());
        await TypeOverDayAsync(page, date, "03");
        Assert.AreEqual("2026-11-03", await date.InputValueAsync());

        await page.Locator(".lesson-admin").Filter(new() { HasText = "Les aanpassen" })
            .GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Les 2: Rechtsdraai (di 3 nov)" }).WaitForAsync();

        using HttpClient client = new() { BaseAddress = new Uri(Site.BaseUrl) };
        List<CourseDto>? courses = await client.GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto);
        LessonDto saved = courses!.SelectMany(c => c.Lessons).Single(l => l.Title == "Rechtsdraai");
        Assert.AreEqual(new DateOnly(2026, 11, 3), saved.Date);

        // The diary lists the lesson on its new date.
        await page.GotoAsync(Site.BaseUrl + "/dagboek?soort=les");
        await page.Locator(".entry").Filter(new() { HasText = "Rechtsdraai" }).GetByText("3 nov").WaitForAsync();
    }

    [TestMethod]
    public async Task TypingTheDayOfAMomentKeepsMonthAndYear()
    {
        IPage page = await Site.AdminAsync("dagboek");
        ILocator moment = page.Locator(".admin-moments li").Filter(new() { HasText = "Een middag alleen maar timing" });
        await moment.GetByRole(AriaRole.Button, new() { Name = "Aanpassen" }).ClickAsync();

        ILocator date = page.GetByLabel("Datum");
        Assert.AreEqual("2026-11-08", await date.InputValueAsync());
        await TypeOverDayAsync(page, date, "09");
        Assert.AreEqual("2026-11-09", await date.InputValueAsync());

        await page.GetByRole(AriaRole.Button, new() { Name = "Opslaan" }).ClickAsync();
        await page.Locator(".admin-moments li").Filter(new() { HasText = "Een middag alleen maar timing" }).GetByText("9 nov").WaitForAsync();
    }

    /// <summary>Puts the cursor in the first part of the field (the day, in Dutch) and types there.</summary>
    private static async Task TypeOverDayAsync(IPage page, ILocator date, string day)
    {
        await date.FocusAsync();
        await page.Keyboard.TypeAsync(day, new() { Delay = 80 });
        await page.Keyboard.PressAsync("Tab");
    }
}
