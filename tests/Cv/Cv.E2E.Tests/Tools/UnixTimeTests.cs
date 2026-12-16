using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class UnixTimeTests
{
    [TestMethod]
    public async Task Starts_with_now()
    {
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd");
        long stamp = long.Parse(await page.Locator("#stamp").InputValueAsync());
        Assert.IsTrue(Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - stamp) < 60, $"{stamp}");
    }

    [TestMethod]
    [DataRow("1797411600", "Gelezen als seconden.", "2026-12-16T09:00:00.000Z")]
    [DataRow("1797411600000", "Gelezen als milliseconden.", "2026-12-16T09:00:00.000Z")]
    [DataRow("1 797 411 600", "Gelezen als seconden.", "2026-12-16T09:00:00.000Z")]
    [DataRow("1.797.411.600", "Gelezen als seconden.", "2026-12-16T09:00:00.000Z")]
    [DataRow("-14182940", "Gelezen als seconden.", "1969-07-20T20:17:40.000Z")]
    public async Task Recognises_seconds_and_milliseconds(string stamp, string readAs, string iso)
    {
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd");
        await page.Locator("#stamp").FillAsync(stamp);
        await Expect(page.Locator("#read-as")).ToHaveTextAsync(readAs);
        await Expect(page.Locator("#iso")).ToHaveTextAsync(iso);
    }

    [TestMethod]
    public async Task Goes_from_a_local_date_to_a_timestamp_and_says_how_long_ago()
    {
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd");
        await page.GetByLabel("Of kies een datum").FillAsync("2026-07-01T12:00:00");
        await Expect(page.Locator("#stamp")).ToHaveValueAsync("1782900000");
        await Expect(page.Locator("#local")).ToContainTextAsync("1 juli 2026 om 12:00:00");
        await Expect(page.Locator("#utc")).ToContainTextAsync("1 juli 2026 om 10:00:00");

        // So far ahead that its seconds would pass for milliseconds.
        await page.GetByLabel("Of kies een datum").FillAsync("9000-01-01T00:00:00");
        await Expect(page.Locator("#local")).ToContainTextAsync("1 januari 9000");

        long stamp = DateTimeOffset.UtcNow.AddDays(-3).ToUnixTimeSeconds();
        await page.Locator("#unit").SelectOptionAsync("auto");
        await page.Locator("#stamp").FillAsync($"{stamp}");
        await Expect(page.Locator("#relative")).ToHaveTextAsync("3 dagen geleden");
    }

    [TestMethod]
    [DataRow("", "Vul een tijdstempel in")]
    [DataRow("gisteren", "Dit is geen getal")]
    [DataRow("1797411600000000000", "Dit getal is te groot")]
    public async Task Says_what_is_wrong(string stamp, string problem)
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd", problems);
        await page.Locator("#stamp").FillAsync(stamp);
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync(problem);
        await Expect(page.Locator("#iso")).ToBeHiddenAsync();
        Assert.IsEmpty(problems);
    }

    [TestMethod]
    public async Task The_clocks_and_the_sum_follow_the_moment()
    {
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd");
        await page.Locator("#stamp").FillAsync("1797411600");
        await Expect(page.Locator("[data-clock-time]")).ToHaveTextAsync(["10:00", "04:00", "18:00"]);
        await page.Locator("#shift").FillAsync("6");
        await Expect(page.Locator("[data-clock-time]")).ToHaveTextAsync(["16:00", "10:00", "00:00"]);
        await Expect(page.Locator("#shared-stamp")).ToHaveTextAsync("1.797.433.200");

        await Expect(page.Locator(".specimen")).ToHaveTextAsync("20.803 dagen + 9 uur + 0 min + 0 sec");
        await page.GetByRole(AriaRole.Button, new() { Name = "De maanlanding" }).ClickAsync();
        await Expect(page.Locator(".specimen")).ToHaveTextAsync("-165 dagen + 20 uur + 17 min + 40 sec");
        await Expect(page.Locator("#landmark-text")).ToContainTextAsync("20 juli 1969");
    }

    [TestMethod]
    public async Task The_counter_overflows_and_the_stopwatch_waits_for_a_click()
    {
        IPage page = await Site.OpenAsync("gereedschap/unix-tijd");
        // A clock the test moves on, so nobody has to wait.
        await page.Clock.InstallAsync();
        await page.ReloadAsync();
        ILocator next = page.GetByRole(AriaRole.Button, new() { Name = "Eén seconde verder" });
        await next.ClickAsync();
        await next.ClickAsync();
        await Expect(page.Locator("#meter")).ToHaveTextAsync("2.147.483.647");
        await next.ClickAsync();
        await Expect(page.Locator("#meter")).ToHaveTextAsync("-2.147.483.648");
        await Expect(page.Locator("#meter-text")).ToContainTextAsync("13 december 1901 om 20:45:52 UTC");

        string before = await page.Locator("#watch").InnerTextAsync();
        await page.Clock.RunForAsync(3000);
        await Expect(page.Locator("#watch")).ToHaveTextAsync(before);
        await page.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true }).ClickAsync();
        await Expect(page.Locator("#watch")).Not.ToHaveTextAsync(before);
        await Expect(page.Locator("#watch-button")).ToHaveTextAsync("Stop");
    }
}
