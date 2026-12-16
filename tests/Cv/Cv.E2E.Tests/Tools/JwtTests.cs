using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class JwtTests
{
    private const string Header = """{"alg":"HS256","typ":"JWT"}""";
    private const string FestivalKey = "tent-14-blauw";

    [TestMethod]
    public async Task The_example_is_a_real_token_that_is_still_valid()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        await Expect(page.Locator("#token-state")).ToHaveTextAsync("Nog niet verlopen. Dat gebeurt over 50 minuten.");
        await Expect(page.Locator("#token-payload")).ToContainTextAsync("\"naam\": \"Jip\"");
        await Expect(page.Locator("#own-lifetime")).ToContainTextAsync("in totaal 1 uur geldig");

        string token = await page.Locator("#token").InputValueAsync();
        string signed = token[..token.LastIndexOf('.')];
        Assert.AreEqual($"{signed}.{Stamp(signed, FestivalKey)}", token);
        await Expect(page.Locator(".specimen")).ToHaveTextAsync(token);
    }

    [TestMethod]
    public async Task A_token_pasted_before_the_example_is_ready_stays()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        // The example comes only when the test lets it through.
        await page.AddInitScriptAsync("""
            const sign = SubtleCrypto.prototype.sign;
            const ready = new Promise((go) => (window.letThrough = go));
            SubtleCrypto.prototype.sign = async function (...all) { await ready; return sign.apply(this, all); };
            """);
        await page.ReloadAsync();
        await page.Locator("#token").FillAsync(Token("""{"exp":1700000000}"""));
        await Expect(page.Locator("#token-state")).ToContainTextAsync("Verlopen");
        await page.EvaluateAsync("async () => { letThrough(); await new Promise((next) => setTimeout(next)); }");
        await Expect(page.Locator("#token-state")).ToContainTextAsync("Verlopen");
        await Expect(page.Locator("#token")).ToHaveValueAsync(Token("""{"exp":1700000000}"""));
    }

    [TestMethod]
    public async Task Reads_a_token_from_a_header_and_sees_it_has_expired()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        await page.Locator("#token").FillAsync("Authorization: Bearer " + Token("""{"naam":"Zoë <b>","exp":1700000000}"""));
        await Expect(page.Locator("#token-state")).ToHaveTextAsync(new Regex("^Verlopen, .* geleden\\.$"));
        await Expect(page.Locator("#token-times")).ToContainTextAsync("14 november 2023");
        await Expect(page.Locator("#token-payload")).ToContainTextAsync("Zoë <b>");
        await Expect(page.Locator("#token-problem")).ToBeEmptyAsync();
    }

    [TestMethod]
    [DataRow("hallo", "staat geen enkele punt")]
    [DataRow("a.b.c.d.e", "versleuteld")]
    [DataRow("e30.e!0.x", "De inhoud is niet te lezen: teken 2")]
    [DataRow("aGFsbG8.e30.x", "De kop is uit te pakken, maar er zit geen geldige JSON in.")]
    [DataRow("e30.W10.x", "De inhoud is wel JSON, maar geen object")]
    [DataRow("e30.e30.", "De handtekening ontbreekt.")]
    [DataRow("..", "De kop is leeg.")]
    public async Task Says_what_is_wrong(string token, string message)
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/jwt", problems);
        await page.Locator("#token").FillAsync(token);
        await Expect(page.Locator("#token-problem")).ToContainTextAsync(message);
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    [DataRow("""{"exp":"morgen"}""", "\"morgen\" is geen tijd in seconden", "De eindtijd is niet te lezen.")]
    [DataRow("""{"exp":1900000000000}""", "lijkt in milliseconden te staan", "Nog niet verlopen.")]
    [DataRow("""{"nbf":4000000000}""", "Geldig vanaf", "Nog niet geldig.")]
    [DataRow("""{"sub":"1"}""", "", "Deze token heeft geen eindtijd")]
    public async Task Reads_strange_times(string payload, string times, string state)
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        await page.Locator("#token").FillAsync(Token(payload));
        await Expect(page.Locator("#token-state")).ToContainTextAsync(state);
        await Expect(page.Locator("#token-times")).ToContainTextAsync(times);
    }

    [TestMethod]
    public async Task A_long_token_fits_a_phone()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        await page.Locator("#token").FillAsync(Token($$"""{"scope":"{{new string('x', 900)}}"}"""));
        await page.GetByRole(AriaRole.Button, new() { Name = "Inhoud", Exact = true }).ClickAsync();
        await Expect(page.Locator("[data-explains=payload]")).ToContainTextAsync("xxx…");
        await Site.FitsAsync(page);
    }

    [TestMethod]
    public async Task A_changed_role_needs_a_stamp_with_the_right_key()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        ILocator door = page.Locator("#door");
        await Expect(page.Locator("#token-state")).Not.ToBeEmptyAsync();
        await Expect(door).ToContainTextAsync("Loop maar door, bezoeker.");

        await page.GetByLabel("Rol op het bandje").SelectOptionAsync("beheerder");
        await Expect(door).ToContainTextAsync("Hier is mee geknoeid");

        await page.GetByRole(AriaRole.Button, new() { Name = "Zet een stempel" }).ClickAsync();
        await Expect(door).ToContainTextAsync("verkeerde sleutel");

        await page.GetByLabel("Stempel zelf, met deze sleutel").FillAsync(FestivalKey);
        await page.GetByRole(AriaRole.Button, new() { Name = "Zet een stempel" }).ClickAsync();
        await Expect(door).ToContainTextAsync("Loop maar door, beheerder.");
        string signed = $"{Pack(Header)}.{Pack("""{"naam":"Jip","rol":"beheerder"}""")}";
        await Expect(page.Locator("#stamp-on")).ToHaveTextAsync(Stamp(signed, FestivalKey));
    }

    [TestMethod]
    public async Task A_shorter_life_means_more_wristbands()
    {
        IPage page = await Site.OpenAsync("gereedschap/jwt");
        await Expect(page.Locator("#token-state")).Not.ToBeEmptyAsync();
        await page.GetByLabel("Zo lang is een bandje geldig").FillAsync("0");
        await Expect(page.Locator("#lifetime-finder")).ToContainTextAsync("5 minuten");
        await Expect(page.Locator("#lifetime-owner")).ToContainTextAsync("96 bandjes");
    }

    private static string Token(string payload) => $"{Pack(Header)}.{Pack(payload)}.stempel";

    private static string Pack(string text) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(text));

    private static string Stamp(string signed, string key) =>
        WebEncoders.Base64UrlEncode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(signed)));
}
