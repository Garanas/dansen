using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class RegexTests
{
    [TestMethod]
    public async Task Marks_every_match_and_lists_the_groups_with_their_names()
    {
        IPage page = await OpenAsync(@"(?<uur>\d{1,2}):(\d{2})(?<s>:\d{2})?", "g", "Om 9:05 of 14:35:10 <b>");
        await Expect(page.Locator("#count")).ToHaveTextAsync("2 treffers");
        await Expect(page.Locator("#marked mark")).ToHaveTextAsync(["9:05", "14:35:10"]);
        await Expect(page.Locator("#marked")).ToHaveTextAsync("Om 9:05 of 14:35:10 <b>");
        await Expect(page.Locator("#matches li").First.Locator("dt")).ToHaveTextAsync(["1, uur", "groep 2", "3, s"]);
        await Expect(page.Locator("#matches li").First.Locator("dd")).ToHaveTextAsync(["9", "05", "deed niet mee"]);

        await page.GetByLabel("Opties").FillAsync("");
        await Expect(page.Locator("#count")).ToHaveTextAsync("1 treffer");
    }

    [TestMethod]
    public async Task Empty_matches_end_and_so_does_a_long_list()
    {
        IPage page = await OpenAsync("a*", "g", "baab");
        await Expect(page.Locator("#count")).ToHaveTextAsync("4 treffers");
        await page.Locator("#text").FillAsync(new string('b', 4999));
        await Expect(page.Locator("#count")).ToHaveTextAsync("5.000 treffers, waarvan de eerste 1.000 gekleurd");
        await Expect(page.Locator("#matches li").Last).ToHaveTextAsync("en nog 4.980");
    }

    [TestMethod]
    [DataRow("(a", "g", "De ( op plek 1 wordt nergens gesloten.")]
    [DataRow("a)", "g", "De ) op plek 2 sluit niets.")]
    [DataRow("[(", "g", "De [ op plek 1 wordt nergens gesloten.")]
    [DataRow("*a", "g", "De * op plek 1 zegt hoe vaak iets mag, maar er staat niets voor.")]
    [DataRow("[z-a]", "g", "Een bereik staat achterstevoren.")]
    [DataRow("a", "gx", "De optie “x” bestaat niet.")]
    [DataRow("a", "gg", "De optie “g” staat er twee keer.")]
    public async Task Says_what_is_wrong_with_the_expression(string pattern, string flags, string message)
    {
        IPage page = await OpenAsync(pattern, flags, "aap");
        await Expect(page.Locator("#error")).ToContainTextAsync(message);
        await Expect(page.Locator("#marked")).ToHaveTextAsync("aap");
        await Expect(page.Locator("#marked mark")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task A_pattern_that_never_finishes_is_stopped_and_the_page_keeps_working()
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/regex", problems);
        await page.Locator("#queue").FillAsync("40");
        await Expect(page.Locator("#queue-ways")).ToHaveTextAsync("549.755.813.888");
        await page.GetByRole(AriaRole.Button, new() { Name = "Laat het gereedschap dit proberen" }).ClickAsync();
        await Expect(page.Locator("#error")).ToContainTextAsync("Na een seconde zoeken gestopt.");

        await page.GetByLabel("Expressie", new() { Exact = true }).FillAsync("a+");
        await Expect(page.Locator("#count")).ToHaveTextAsync("1 treffer");
        await Expect(page.Locator("#error")).ToBeHiddenAsync();
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    [DataRow("Postcode", "Alles past. Gevonden: 3511 AB")]
    [DataRow("Gulzig", "Alles past. Gevonden: \"ja\" of \"nee\"")]
    [DataRow("Zuinig", "Alles past. Gevonden: \"ja\"")]
    public async Task The_walk_ends_at_the_match(string example, string end)
    {
        IPage page = await Site.OpenAsync("gereedschap/regex");
        await page.GetByRole(AriaRole.Button, new() { Name = example, Exact = true }).ClickAsync();
        ILocator next = page.GetByRole(AriaRole.Button, new() { Name = "Volgende stap" });
        while (await next.IsEnabledAsync())
        {
            await next.ClickAsync();
        }

        await Expect(page.Locator("#walk-words")).ToHaveTextAsync(end);
        await page.GetByRole(AriaRole.Button, new() { Name = "Stap terug" }).ClickAsync();
        await Expect(page.Locator("#walk-text [data-sign]")).ToHaveAttributeAsync("data-sign", "✓");
    }

    [TestMethod]
    public async Task A_challenge_says_what_is_missing_and_when_it_is_right()
    {
        IPage page = await Site.OpenAsync("gereedschap/regex");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tijden" }).ClickAsync();
        ILocator challenge = page.Locator(".challenge:visible");
        ILocator verdict = challenge.Locator(".challenge-verdict");

        await challenge.GetByLabel("Jouw expressie").FillAsync(@"\d{2}:\d{2}");
        await Expect(verdict).ToHaveTextAsync("Je hebt er 2 van de 3. “9:05” mis je nog.");
        await challenge.GetByLabel("Jouw expressie").FillAsync(@"\d+");
        await Expect(verdict).ToContainTextAsync("je vindt ook “9”");
        await challenge.GetByLabel("Jouw expressie").FillAsync(@"\d+:\d+");
        await Expect(verdict).ToHaveTextAsync("✓ Goed gespeurd. Je hebt ze alle 3.");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "✓ Tijden" })).ToBeVisibleAsync();
    }

    private static async Task<IPage> OpenAsync(string pattern, string flags, string text)
    {
        IPage page = await Site.OpenAsync("gereedschap/regex");
        await page.Locator("#pattern").FillAsync(pattern);
        await page.Locator("#flags").FillAsync(flags);
        await page.Locator("#text").FillAsync(text);
        return page;
    }
}
