using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class PasswordTests
{
    [TestMethod]
    public async Task Has_the_length_asked_and_every_kind_every_time()
    {
        IPage page = await Site.OpenAsync("gereedschap/wachtwoord");
        await Expect(page.Locator("#password")).ToHaveTextAsync(new Regex("^.{20}$"));
        await page.Locator("#size").FillAsync("8");

        HashSet<string> seen = [];
        for (int i = 0; i < 30; i++)
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Maak een nieuw" }).ClickAsync();
            string made = await page.Locator("#password").InnerTextAsync();
            Assert.IsTrue(Regex.IsMatch(made, "^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[!#$%&*+\\-=?@_]).{8}$"), made);
            seen.Add(made);
        }

        Assert.HasCount(30, seen);
        await Expect(page.Locator("#strength")).ToContainTextAsync("Ongeveer 50 bits toeval: 8 tekens, elk uit 74 mogelijkheden.");
    }

    [TestMethod]
    public async Task Leaves_out_what_is_not_chosen_and_what_looks_alike()
    {
        IPage page = await Site.OpenAsync("gereedschap/wachtwoord");
        await page.GetByLabel("Hoofdletters", new() { Exact = true }).UncheckAsync();
        await page.GetByLabel("Leestekens", new() { Exact = true }).UncheckAsync();
        await page.GetByLabel("Zonder l, I, 1, O en 0").CheckAsync();
        await page.Locator("#size").FillAsync("64");
        await Expect(page.Locator("#password")).ToHaveTextAsync(new Regex("^[a-km-z2-9]{64}$"));
    }

    [TestMethod]
    public async Task Asks_for_at_least_one_kind()
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/wachtwoord", problems);
        foreach (string kind in (string[])["Kleine letters", "Hoofdletters", "Cijfers", "Leestekens"])
        {
            await page.GetByLabel(kind, new() { Exact = true }).UncheckAsync();
        }

        await Expect(page.Locator("#password-error")).ToContainTextAsync("Kies minstens één soort teken");
        await Expect(page.Locator("#password")).ToBeEmptyAsync();
        await page.GetByLabel("Cijfers", new() { Exact = true }).CheckAsync();
        await Expect(page.Locator("#password-error")).ToBeEmptyAsync();
        await Expect(page.Locator("#password")).ToHaveTextAsync(new Regex("^[0-9]{20}$"));
        Assert.IsEmpty(problems);
    }

    [TestMethod]
    public async Task The_lock_shows_what_a_wheel_more_does_and_takes_the_password_over()
    {
        IPage page = await Site.OpenAsync("gereedschap/wachtwoord");
        await Expect(page.Locator("#lock-time")).ToHaveTextAsync("17 minuten");

        await page.Locator("#guesser").SelectOptionAsync("100000000000");
        await page.Locator("#wheel-kind").SelectOptionAsync("lower");
        await page.Locator("#wheels").FillAsync("8");
        await Expect(page.Locator(".wheel")).ToHaveCountAsync(8);
        await Expect(page.Locator("#lock-time")).ToHaveTextAsync("2,1 seconden");
        await page.Locator("#wheels").FillAsync("12");
        await Expect(page.Locator("#lock-time")).ToHaveTextAsync("11 dagen");

        await page.Locator("#wheel-kind").SelectOptionAsync("own");
        string made = await page.Locator("#password").InnerTextAsync();
        Assert.AreEqual(made, string.Concat(await page.Locator(".wheel b").AllInnerTextsAsync()));
        await Expect(page.Locator("#lock-time")).ToHaveTextAsync("Langer dan het heelal bestaat");
    }

    [TestMethod]
    public async Task Dice_choose_words_until_there_are_six()
    {
        IPage page = await Site.OpenAsync("gereedschap/wachtwoord");
        await Expect(page.Locator("#long-list")).ToHaveTextAsync("10 uur");
        ILocator more = page.Locator("#throw");
        await more.ClickAsync();
        await Expect(page.Locator("#long-list")).ToHaveTextAsync("9 jaar");
        await more.ClickAsync();
        await Expect(page.Locator("#long-list")).ToHaveTextAsync("70.000 jaar");
        await Expect(more).ToBeDisabledAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Begin opnieuw" }).ClickAsync();
        await Expect(page.Locator("#thrown li")).ToHaveCountAsync(1);
        await Expect(page.Locator("#thrown b")).ToHaveTextAsync(new Regex("^[a-z]+$"));
    }
}
