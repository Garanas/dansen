using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class CronTests
{
    /// <summary>The tool in Amsterdam, where it is always the same moment: by default Wednesday 16 December 2026, 13:00:30.</summary>
    private static async Task<IPage> OpenAsync(string now = "2026-12-16T12:00:30Z")
    {
        IPage page = await Site.OpenAsync("gereedschap/cron");
        await page.Clock.SetFixedTimeAsync(DateTime.Parse(now, null, System.Globalization.DateTimeStyles.AdjustToUniversal));
        await page.ReloadAsync();
        return page;
    }

    private static ILocator Row(IPage page, int index) => page.Locator("#times tr").Nth(index);

    [TestMethod]
    [DataRow("0 3 * * 1", "Elke maandag om 03:00.", "maandag 21 dec 2026", "03:00", "over 5 dagen")]
    [DataRow("*/5 * * * *", "Elke 5 minuten.", "woensdag 16 dec 2026", "13:05", "over 5 minuten")]
    [DataRow("0 9-17 * * MON-FRI", "Elk uur van 09:00 tot en met 17:00, op werkdagen (maandag tot en met vrijdag).", "woensdag 16 dec 2026", "14:00", "over 1 uur")]
    [DataRow("0 4 * jan,JUL 7", "Elke zondag in januari en juli om 04:00.", "zondag 3 jan 2027", "04:00", "over 18 dagen")]
    [DataRow("0 0 29 2 *", "Elk jaar op 29 februari om 00:00.", "dinsdag 29 feb 2028", "00:00", "over 14 maanden")]
    [DataRow("@daily", "Elke dag om 00:00.", "donderdag 17 dec 2026", "00:00", "over 11 uur")]
    [DataRow("- cron: '30 5 * * 1,3' # 's nachts", "Elke maandag en woensdag om 05:30.", "maandag 21 dec 2026", "05:30", "over 5 dagen")]
    [DataRow("15 3 1 * * /usr/bin/opruimen --alles", "Op de 1e van elke maand om 03:15.", "vrijdag 1 jan 2027", "03:15", "over 16 dagen")]
    public async Task Reads_a_line_and_finds_the_next_time(string line, string sentence, string day, string time, string until)
    {
        IPage page = await OpenAsync();
        await page.Locator("#line").FillAsync(line);
        await Expect(page.Locator("#sentence")).ToHaveTextAsync(sentence);
        await Expect(page.Locator("#times tr")).ToHaveCountAsync(10);
        await Expect(Row(page, 0).Locator("td").Nth(0)).ToHaveTextAsync(day);
        await Expect(Row(page, 0).Locator("td").Nth(1)).ToHaveTextAsync(time);
        await Expect(Row(page, 0).Locator("td").Nth(2)).ToContainTextAsync(until);
    }

    [TestMethod]
    [DataRow("", "Typ een cronregel")]
    [DataRow("0 3 * *", "Ik zie 4 velden")]
    [DataRow("0 25 * * *", "Het tweede veld (uur) is ‘25’. Toegestaan: 0 tot en met 23.")]
    [DataRow("0 0 * * FRI-SUN", "Schrijf 5-7: zondag is ook 7.")]
    [DataRow("*/0 * * * *", "Het eerste veld (minuut)")]
    [DataRow("0 0 12 * * ?", "Dit zijn zes velden")]
    [DataRow("0 0 12 1 1 ? 2027", "Dit zijn zeven velden")]
    [DataRow("0 0 L * *", "De L betekent")]
    [DataRow("0 0 15W * *", "De W betekent")]
    [DataRow("0 0 * * 5#2", "Met # kies je")]
    [DataRow("@soms", "@soms ken ik niet")]
    [DataRow("<b>x</b> * * * *", "Het eerste veld (minuut) is ‘<b>x</b>’")]
    public async Task Says_what_is_wrong_and_where(string line, string message)
    {
        IPage page = await OpenAsync();
        await page.Locator("#line").FillAsync(line);
        await Expect(page.Locator("#line-error")).ToContainTextAsync(message);
        await Expect(page.Locator("#cron-result")).ToBeHiddenAsync();

        await page.Locator("#line").FillAsync("0 3 * * 1");
        await Expect(page.Locator("#line-error")).ToHaveTextAsync("");
        await Expect(page.Locator("#sentence")).ToHaveTextAsync("Elke maandag om 03:00.");
    }

    [TestMethod]
    public async Task Knows_lines_without_times()
    {
        IPage page = await OpenAsync();
        await page.Locator("#line").FillAsync("0 0 30 2 *");
        await Expect(page.Locator("#sentence")).ToHaveTextAsync("Nooit. Deze datum bestaat niet.");
        await Expect(page.Locator("#times-block")).ToBeHiddenAsync();

        await page.Locator("#line").FillAsync("@reboot");
        await Expect(page.Locator("#sentence")).ToHaveTextAsync("Eén keer, als de computer opstart.");
        await Expect(page.Locator("#cron-schedule")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task One_of_the_two_day_fields_is_enough_unless_one_starts_with_a_star()
    {
        IPage page = await OpenAsync("2026-11-01T00:00:30Z");
        await page.Locator("#line").FillAsync("0 0 12 * 5");
        await Expect(page.Locator("#notes")).ToContainTextAsync("één van de twee genoeg");
        await Expect(Row(page, 0)).ToContainTextAsync("vrijdag 6 nov");
        await Expect(Row(page, 1)).ToContainTextAsync("donderdag 12 nov");

        await page.Locator("#line").FillAsync("0 0 */2 * 5");
        await Expect(page.Locator("#notes")).ToContainTextAsync("allebei kloppen");
        await Expect(Row(page, 0)).ToContainTextAsync("vrijdag 13 nov");
        await Expect(Row(page, 1)).ToContainTextAsync("vrijdag 27 nov");
    }

    [TestMethod]
    public async Task Tells_about_a_time_the_clock_skips_or_shows_twice()
    {
        IPage page = await OpenAsync("2027-03-26T12:00:30Z");
        await page.Locator("#line").FillAsync("30 2 * * *");
        await Expect(page.Locator("#times tr")).ToHaveCountAsync(11);
        await Expect(page.Locator("#times .missing")).ToHaveTextAsync(new Regex("zondag 28 mrt 2027.*bestaat dan niet"));
        await Expect(Row(page, 2)).ToContainTextAsync("maandag 29 mrt");
        await Expect(page.Locator("#notes")).ToContainTextAsync("bestaat 02:30 niet");

        // In UTC no hour is ever missing.
        await page.GetByLabel("Tijdzone").SelectOptionAsync("utc");
        await Expect(page.Locator("#times .missing")).ToHaveCountAsync(0);
        await Expect(Row(page, 1)).ToContainTextAsync("zondag 28 mrt 2027");
        await Expect(Row(page, 1)).ToContainTextAsync("04:30 bij jou");

        page = await OpenAsync("2027-10-30T12:00:30Z");
        await page.Locator("#line").FillAsync("30 2 * * *");
        await Expect(Row(page, 0)).ToContainTextAsync("de eerste keer dat het zo laat is");
        await Expect(Row(page, 1)).ToContainTextAsync("zondag 31 okt 2027");
        await Expect(Row(page, 1)).ToContainTextAsync("de tweede keer dat het zo laat is");
        await Expect(page.Locator("#notes")).ToContainTextAsync("twee keer 02:30");
    }

    [TestMethod]
    public async Task Choices_fill_in_the_line()
    {
        IPage page = await OpenAsync();
        await page.GetByLabel("Hoe vaak").SelectOptionAsync("month");
        await page.GetByLabel("Op dag").FillAsync("15");
        await page.GetByLabel("Om", new() { Exact = true }).FillAsync("04:17");
        await Expect(page.Locator("#line")).ToHaveValueAsync("17 4 15 * *");
        await Expect(page.Locator("#sentence")).ToHaveTextAsync("Op de 15e van elke maand om 04:17.");

        await page.GetByLabel("Hoe vaak").SelectOptionAsync("minutes");
        await page.Locator("#each").SelectOptionAsync("10");
        await Expect(page.Locator("#line")).ToHaveValueAsync("*/10 * * * *");

        await page.Locator("#line").FillAsync("1 2 3 4 5");
        await Expect(page.GetByLabel("Hoe vaak")).ToHaveValueAsync("");
    }

    [TestMethod]
    public async Task The_story_follows_the_line_and_the_clerk_starts_the_job()
    {
        IPage page = await OpenAsync();
        await page.Locator("#line").FillAsync("30 8 * * 2");
        await Expect(page.Locator(".specimen")).ToHaveTextAsync("30 8 * * 2");
        await Expect(page.Locator("#station-time")).ToHaveTextAsync("08:28");
        await Expect(page.Locator("#clerk-says")).ToContainTextAsync("Eén loket zegt nee");

        ILocator forward = page.GetByRole(AriaRole.Button, new() { Name = "1 minuut verder" });
        await forward.ClickAsync();
        await forward.ClickAsync();
        await Expect(page.Locator("#windows [data-answer=ja]")).ToHaveCountAsync(5);
        await Expect(page.Locator("#clerk-says")).ToContainTextAsync("de taak vertrekt");

        await page.GetByRole(AriaRole.Button, new() { Name = "Naar het volgende vertrek" }).ClickAsync();
        await Expect(page.Locator("#station-date")).ToHaveTextAsync("dinsdag 29 december 2026");

        await Expect(page.Locator("#trap-month .goes")).ToHaveCountAsync(4);
        await page.Locator("#trap-day").SelectOptionAsync("*/2");
        await Expect(page.Locator("#trap-count")).ToContainTextAsync("2 keer in november 2026");
    }
}
