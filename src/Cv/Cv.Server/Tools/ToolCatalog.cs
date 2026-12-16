using Cv.Server.Drawings;

namespace Cv.Server.Tools;

/// <summary>Every tool, in the order of the site.</summary>
public static class ToolCatalog
{
    private const string Make = "Maken";
    private const string Read = "Lezen en omzetten";
    private const string Files = "Bestanden";
    private const string Check = "Controleren";

    public static readonly IReadOnlyList<Tool> All =
    [
        new("qr-code", "QR-code maken", Make, "Maak een QR-code van een link, tekst of wifi-netwerk, of honderden tegelijk uit een CSV. Bewaar als SVG of PNG.",
            "qr barcode wifi scannen csv excel bulk lijst", Drawing.Of("sample-qr"), typeof(QrCode.QrCodeForm), typeof(QrCode.QrCodeStory)),
        new("lorem-ipsum", "Lorem ipsum", Make, "Opvultekst in alinea’s, zinnen of woorden, ook als HTML.",
            "dummy tekst placeholder vultekst", new("Lorem ipsum dolor sit amet"), typeof(LoremIpsum.LoremIpsumForm), typeof(LoremIpsum.LoremIpsumStory)),
        new("uuid", "UUID maken", Make, "Maak één of honderden UUID’s (GUID’s) tegelijk, versie 4 of versie 7.",
            "guid id sleutel uniek", new("3f9a1c5e-…-b27d"), typeof(Uuid.UuidForm), typeof(Uuid.UuidStory)),
        new("wachtwoord", "Wachtwoord maken", Make, "Een sterk, willekeurig wachtwoord dat je browser niet verlaat.",
            "password veilig geheim random", new("k7#Tm_w9RqZ"), typeof(Password.PasswordForm), typeof(Password.PasswordStory)),
        new("json", "JSON opmaken", Read, "Maak JSON leesbaar of juist compact, en zie op welke regel de fout zit.",
            "format pretty print valideren minify", new("{ &quot;ok&quot;: true }"), typeof(Json.JsonForm), typeof(Json.JsonStory)),
        new("coderen", "Base64 en URL", Read, "Zet tekst om naar Base64 (ook URL-veilig), een URL of HTML, en weer terug.",
            "encode decode urlencode html entities", new("SGFsbG8h"), typeof(Encoding.EncodingForm), typeof(Encoding.EncodingStory)),
        new("jwt", "JWT lezen", Read, "Bekijk wat er in een JSON Web Token staat en wanneer hij verloopt.",
            "token bearer claims oauth", new("eyJhbGciOi…"), typeof(Jwt.JwtForm), typeof(Jwt.JwtStory)),
        new("unix-tijd", "Unix-tijd", Read, "Reken een Unix-tijdstempel om naar een datum en terug.",
            "timestamp epoch datum seconden", new("1 797 411 600"), typeof(UnixTime.UnixTimeForm), typeof(UnixTime.UnixTimeStory)),
        new("cron", "Cron lezen", Read, "Zie in gewone taal wanneer een cronregel afgaat, met de eerstvolgende keren erbij.",
            "crontab planning schema taak scheduler github actions", new("0 3 * * 1"), typeof(Cron.CronForm), typeof(Cron.CronStory)),
        new("afbeelding", "Afbeelding omzetten", Files, "Zet afbeeldingen om naar PNG, JPG of WebP, maak ze kleiner en zie hoeveel het scheelt.",
            "png jpg jpeg webp avif convert verkleinen comprimeren foto resize", new("foto.png → .webp"), typeof(Picture.PictureForm), typeof(Picture.PictureStory)),
        new("ico", "Favicon maken", Files, "Maak van één plaatje een .ico met alle formaten, en de losse iconen voor je site.",
            "ico icoon icon favicon png svg apple-touch-icon", new("favicon.ico"), typeof(Favicon.FaviconForm), typeof(Favicon.FaviconStory)),
        new("gegevens", "CSV, JSON en YAML", Files, "Zet gegevens om van CSV, JSON of YAML naar een van de andere twee.",
            "converteren convert tabel excel yml data", new("a;b → [{ … }]"), typeof(Data.DataForm), typeof(Data.DataStory)),
        new("xml", "XML en XSD", Files, "Maak XML leesbaar, zie waar de fout zit en controleer hem tegen een XSD-schema.",
            "xsd schema valideren format pretty print soap", new("&lt;reis klasse=&quot;2&quot;/&gt;"), typeof(Xml.XmlForm), typeof(Xml.XmlStory)),
        new("mijn-ip", "Mijn IP-adres", Check, "Zie je IP-adres, wat je browser meestuurt en wat een site nog meer over je verbinding weet.",
            "ip adres ipv4 ipv6 wat is mijn ip user agent kopregels headers verbinding provider vpn", new("203.0.113.42"), typeof(Connection.ConnectionForm), typeof(Connection.ConnectionStory)),
        new("hash", "Hash berekenen", Check, "SHA-256, SHA-512 en meer, van tekst of van een bestand.",
            "sha sha256 checksum vingerafdruk", new("sha256:9f86d0…"), typeof(Hash.HashForm), typeof(Hash.HashStory)),
        new("regex", "Regex testen", Check, "Probeer een reguliere expressie op je eigen tekst en zie elke groep.",
            "regexp reguliere expressie patroon zoeken", new(@"/\d{4}\s?[A-Z]{2}/g"), typeof(Regex.RegexForm), typeof(Regex.RegexStory)),
        new("kleur", "Kleur en contrast", Check, "Zet een kleur om naar hex, RGB en HSL en controleer of tekst leesbaar is.",
            "color rgb hsl wcag toegankelijkheid", new("<span style=\"background:#2b5fae;color:#fff;border-radius:8px;padding:8px 14px\">6,26 : 1</span>"), typeof(Colour.ColourForm), typeof(Colour.ColourStory)),
        new("tekst", "Tekst en namen", Check, "Tel woorden en tekens, en maak camelCase, kebab-case of een slug.",
            "woorden tellen slug snake case", new("mijnNieuweKlasse"), typeof(TextCase.TextCaseForm), typeof(TextCase.TextCaseStory)),
        new("vergelijken", "Teksten vergelijken", Check, "Leg twee teksten naast elkaar en zie per regel en per woord wat er veranderde.",
            "diff compare verschil versies merge", new("− oud&nbsp;&nbsp;+ nieuw"), typeof(Compare.CompareForm), typeof(Compare.CompareStory)),
    ];

    public static readonly IReadOnlyList<IGrouping<string, Tool>> Groups = [.. All.GroupBy(tool => tool.Group)];

    /// <summary>In the footer of every page.</summary>
    public static readonly IReadOnlyList<Tool> Popular = [Find("qr-code")!, Find("lorem-ipsum")!, Find("json")!];

    public static Tool? Find(string slug) => All.FirstOrDefault(tool => tool.Slug == slug);
}
