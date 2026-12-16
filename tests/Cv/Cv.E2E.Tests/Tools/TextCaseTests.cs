using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class TextCaseTests
{
    [TestMethod]
    [DataRow("Crème brûlée voor beginners", "cremeBruleeVoorBeginners", "creme_brulee_voor_beginners")]
    [DataRow("mijnHTMLPagina versie 2", "mijnHtmlPaginaVersie2", "mijn_html_pagina_versie_2")]
    [DataRow("Foto’s en PDFs uit de Hauptstraße", "fotosEnPdfsUitDeHauptstrasse", "fotos_en_pdfs_uit_de_hauptstrasse")]
    [DataRow("  al-in_kebab.en snake!  ", "alInKebabEnSnake", "al_in_kebab_en_snake")]
    public async Task Makes_a_name_in_every_style(string text, string camel, string snake)
    {
        IPage page = await Site.OpenAsync("gereedschap/tekst");
        await page.Locator("#source").FillAsync(text);
        await Expect(page.Locator("#camel")).ToHaveTextAsync(camel);
        await Expect(page.Locator("#pascal")).ToHaveTextAsync(char.ToUpperInvariant(camel[0]) + camel[1..]);
        await Expect(page.Locator("#snake")).ToHaveTextAsync(snake);
        await Expect(page.Locator("#constant")).ToHaveTextAsync(snake.ToUpperInvariant());
        await Expect(page.Locator("#kebab")).ToHaveTextAsync(snake.Replace('_', '-'));
    }

    [TestMethod]
    public async Task Counts_what_a_reader_sees()
    {
        IPage page = await Site.OpenAsync("gereedschap/tekst");
        await page.Locator("#source").FillAsync("Eén hond - en een kat.\nBlaft hij? \U0001F44D\U0001F3FD");
        await Expect(page.Locator("#words")).ToHaveTextAsync("7");
        await Expect(page.Locator("#characters")).ToHaveTextAsync("35");
        await Expect(page.Locator("#without-spaces")).ToHaveTextAsync("27");
        await Expect(page.Locator("#sentences")).ToHaveTextAsync("2");
        await Expect(page.Locator("#lines")).ToHaveTextAsync("2");
        await Expect(page.Locator("#bytes")).ToHaveTextAsync("43");
    }

    [TestMethod]
    [DataRow("", "Typ een tekst")]
    [DataRow("你好", "geen naam van te maken")]
    [DataRow("3 dagen", "niet met een cijfer beginnen")]
    public async Task Says_when_there_is_no_good_name(string text, string note)
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/tekst", problems);
        await page.Locator("#source").FillAsync(text);
        await Expect(page.Locator("#name-note")).ToContainTextAsync(note);
        Assert.IsEmpty(problems);
    }

    [TestMethod]
    public async Task One_capital_changes_the_meaning()
    {
        IPage page = await Site.OpenAsync("gereedschap/tekst");
        await page.Locator("#cut").FillAsync("6");
        await Expect(page.Locator("#compound")).ToHaveTextAsync("bommelDing");
        await Expect(page.Locator("#compound-text")).ToContainTextAsync("heer Bommel");
        await page.GetByRole(AriaRole.Button, new() { Name = "massagebed" }).ClickAsync();
        await Expect(page.Locator("#compound-text")).ToContainTextAsync("Dit leest nergens naar");
    }

    [TestMethod]
    public async Task The_quiz_explains_and_keeps_the_score()
    {
        IPage page = await Site.OpenAsync("gereedschap/tekst");
        await AnswerAsync("camelCase");
        await Expect(page.Locator("#quiz-text")).ToContainTextAsync("Nee");
        await Expect(page.Locator("#quiz-next")).ToBeHiddenAsync();
        foreach (string answer in new[] { "kebab-case", "camelCase", "snake_case", "PascalCase" })
        {
            await AnswerAsync(answer);
            await page.Locator("#quiz-next").ClickAsync();
        }

        await AnswerAsync("CONSTANT_CASE");
        await Expect(page.Locator("#quiz-text")).ToContainTextAsync("4 van de 5 in één keer goed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Nog een keer" }).ClickAsync();
        await Expect(page.Locator("#quiz-count")).ToHaveTextAsync("Naam 1 van 5");

        Task AnswerAsync(string answer) => page.Locator($"[data-answer={answer}]").ClickAsync();
    }

    [TestMethod]
    public async Task Shows_the_pieces_of_a_character()
    {
        IPage page = await Site.OpenAsync("gereedschap/tekst");
        await Expect(page.Locator("#units")).ToHaveTextAsync("8");
        await page.GetByRole(AriaRole.Button, new() { Name = "Een é in twee stukjes" }).ClickAsync();
        await Expect(page.Locator("#pieces li")).ToHaveCountAsync(2);
        await Expect(page.Locator("#seen")).ToHaveTextAsync("1");
        await Expect(page.Locator("#sample-bytes")).ToHaveTextAsync("3");
    }
}
