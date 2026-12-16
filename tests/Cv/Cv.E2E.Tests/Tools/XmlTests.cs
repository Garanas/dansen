using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class XmlTests
{
    [TestMethod]
    public async Task The_example_passes_both_checks_until_there_is_a_mistake_in_it()
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/xml", problems);
        await Expect(page.Locator("#check-form")).ToHaveAttributeAsync("data-state", "ok");
        await Expect(page.Locator("#check-rules")).ToHaveAttributeAsync("data-state", "ok");
        await Expect(page.Locator("#result")).ToContainTextAsync("  <naar>Groningen</naar>\n  <datum>");

        await page.GetByRole(AriaRole.Button, new() { Name = "Zet er een fout in" }).ClickAsync();
        await Expect(page.Locator("#check-rules")).ToHaveAttributeAsync("data-state", "bad");
        await Expect(page.Locator("#errors")).ToContainTextAsync("“3” mag niet bij attribuut “klasse”. Kies uit: 1, 2.");
        await Expect(page.Locator("#errors [lang=en]")).ToContainTextAsync("is not an element of the set");

        await page.GetByRole(AriaRole.Button, new() { Name = "Zet er een andere fout in" }).ClickAsync();
        await Expect(page.Locator("#check-form")).ToHaveAttributeAsync("data-state", "bad");
        await Expect(page.Locator("#check-rules")).ToHaveAttributeAsync("data-state", "none");
        await Expect(page.Locator("#made")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "XML, regel 5" }).ClickAsync();
        await Expect(page.Locator("#source")).ToBeFocusedAsync();
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    public async Task Formats_without_touching_what_means_something()
    {
        IPage page = await OpenWithoutSchemaAsync();
        await page.Locator("#source").FillAsync("<a><b x='1'/><p>Hoi <i>jij</i> daar</p><!-- c --><![CDATA[]]></a>");
        await Expect(page.Locator("#notes")).ToContainTextAsync("Tekst en tags staan door elkaar");
        await page.Locator("#source").FillAsync("<!DOCTYPE a [<!ENTITY e 'x>y'>]><a><b x='1' /><p>Hoi <i>jij</i> &e;</p><!-- c --><d><![CDATA[<z>]]></d></a>");
        await Expect(page.Locator("#result")).ToHaveTextAsync(
            "<!DOCTYPE a [<!ENTITY e 'x>y'>]>\n<a>\n  <b x='1'/>\n  <p>Hoi <i>jij</i> &e;</p>\n  <!-- c -->\n  <d><![CDATA[<z>]]></d>\n</a>");
        await page.GetByLabel("Inspringen").SelectOptionAsync("compact");
        await Expect(page.Locator("#result")).ToHaveTextAsync("<!DOCTYPE a [<!ENTITY e 'x>y'>]><a><b x='1'/><p>Hoi <i>jij</i> &e;</p><!-- c --><d><![CDATA[<z>]]></d></a>");
    }

    [TestMethod]
    public async Task Stops_bombs_fetches_nothing_and_takes_strange_input()
    {
        List<string> requests = [];
        IPage page = await OpenWithoutSchemaAsync();
        page.Request += (_, request) => requests.Add(request.Url);

        StringBuilder bomb = new("<!DOCTYPE l [<!ENTITY l0 'lol'>");
        for (int i = 1; i < 10; i++)
        {
            bomb.Append($"<!ENTITY l{i} '{string.Concat(Enumerable.Repeat($"&l{i - 1};", 10))}'>");
        }

        await page.Locator("#source").FillAsync(bomb + "]><l>&l9;</l>");
        await Expect(page.Locator("#errors")).ToContainTextAsync("bekende aanval");

        await page.Locator("#source").FillAsync("<!DOCTYPE a SYSTEM 'http://example.com/a.dtd' [<!ENTITY x SYSTEM 'http://example.com/x'>]><a>&x;</a>");
        await Expect(page.Locator("#notes")).ToContainTextAsync("verwijst naar een DTD");
        await page.Locator("#schema").FillAsync("""<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:include schemaLocation="http://example.com/deel.xsd"/></xs:schema>""");
        await Expect(page.Locator("#errors")).ToContainTextAsync("heeft een tweede bestand nodig: http://example.com/deel.xsd");
        Assert.IsEmpty(requests.Where(url => url.Contains("example.com", StringComparison.Ordinal)), string.Join("\n", requests));

        await page.Locator("#source").FillAsync("geen xml");
        await Expect(page.Locator("#errors")).ToContainTextAsync("begint met <");
        await page.Locator("#source").FillAsync("");
        await Expect(page.Locator("#check-form-text")).ToHaveTextAsync("Plak je XML of kies een bestand.");
    }

    [TestMethod]
    public async Task Drafts_a_schema_and_gives_the_old_one_back()
    {
        IPage page = await Site.OpenAsync("gereedschap/xml");
        string before = await page.Locator("#schema").InputValueAsync();
        await page.Locator("#source").FillAsync("<lijst><punt id='1'>0612</punt><punt id='2'>7</punt></lijst>");
        await page.GetByRole(AriaRole.Button, new() { Name = "Maak een XSD van deze XML" }).ClickAsync();
        await Expect(page.Locator("#draft-text")).ToContainTextAsync("ontwerp");
        await Expect(page.Locator("#check-rules")).ToHaveAttributeAsync("data-state", "ok");
        string draft = await page.Locator("#schema").InputValueAsync();
        StringAssert.Contains(draft, "<xs:element name=\"punt\" maxOccurs=\"unbounded\">");
        StringAssert.Contains(draft, "<xs:extension base=\"xs:string\">");
        StringAssert.Contains(draft, "<xs:attribute name=\"id\" type=\"xs:integer\" use=\"required\"/>");

        await page.GetByRole(AriaRole.Button, new() { Name = "Zet mijn XSD terug" }).ClickAsync();
        Assert.AreEqual(before, await page.Locator("#schema").InputValueAsync());
    }

    [TestMethod]
    public async Task A_file_in_an_old_encoding_is_saved_as_utf8()
    {
        IPage page = await OpenWithoutSchemaAsync();
        await page.Locator("#file").SetInputFilesAsync(new FilePayload
        {
            Name = "oud.xml",
            MimeType = "text/xml",
            Buffer = Encoding.Latin1.GetBytes("<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><a>Zoë</a>"),
        });
        await Expect(page.Locator("#result")).ToContainTextAsync("<a>Zoë</a>");
        IDownload file = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als bestand" }).ClickAsync());
        Assert.AreEqual("oud.xml", file.SuggestedFilename);
        Assert.AreEqual("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<a>Zoë</a>\n", await File.ReadAllTextAsync(await file.PathAsync()));
    }

    [TestMethod]
    [DataRow("Vergeet </van>", "bad", "none")]
    [DataRow("Reis naar M&M", "bad", "none")]
    [DataRow("Kies klasse 3", "ok", "bad")]
    [DataRow("Draai de datum om", "ok", "bad")]
    [DataRow("Laat ‘naar’ weg", "ok", "bad")]
    public async Task The_desk_gives_the_right_stamps(string choice, string form, string rules)
    {
        IPage page = await Site.OpenAsync("gereedschap/xml");
        await page.GetByRole(AriaRole.Button, new() { Name = choice }).ClickAsync();
        await Expect(page.Locator("#stamp-form")).ToHaveAttributeAsync("data-state", form);
        await Expect(page.Locator("#stamp-rules")).ToHaveAttributeAsync("data-state", rules);
        await page.GetByRole(AriaRole.Button, new() { Name = "Netjes ingevuld" }).ClickAsync();
        await Expect(page.Locator("#stamp-rules")).ToHaveAttributeAsync("data-state", "ok");
    }

    private static async Task<IPage> OpenWithoutSchemaAsync()
    {
        IPage page = await Site.OpenAsync("gereedschap/xml");
        await page.Locator("#schema").FillAsync("");
        return page;
    }
}
