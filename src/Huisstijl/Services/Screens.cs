using Huisstijl.Examples.Screens;

namespace Huisstijl.Services;

/// <summary>One page design: for which content, how to use it, what a phone does with it, and a working example
/// (shown on its own at /voorbeeld/{Id}). Wire is a 160×100 drawing of it.</summary>
public sealed record Screen(string Id, string Title, string Have, string Use, string Phone, string Component, Type Example, string Wire)
{
    private static string R(string color, double x, double y, double w, double h, double r = 2) =>
        FormattableString.Invariant($"<rect class='{color}' x='{x}' y='{y}' width='{w}' height='{h}' rx='{r}'/>");

    private static string Lines(double x, double y, double w, int count) =>
        string.Concat(Enumerable.Range(0, count).Select(i => R("b", x, y + i * 6, i == count - 1 ? w * .6 : w, 2.5, 1)));

    private static string Each(int[] places, Func<int, string> draw) => string.Concat(places.Select(draw));

    public static readonly IReadOnlyList<Screen> All =
    [
        new("voorpagina", "Voorpagina", "Een ingang voor de hele site",
            "Wie of wat dit is, drie deuren naar de belangrijkste onderdelen, en daaronder wat er nieuw is.",
            "De foto blijft naast de titel staan, de tekst komt eronder. De deuren komen onder elkaar.",
            "FrontPage", typeof(FrontScreen),
            R("c", 34, 6, 20, 24, 5) + R("a", 62, 8, 62, 7) + Lines(62, 20, 60, 2) + Each([10, 58, 106], x => R("d", x, 42, 43, 34, 4) + R("c", x, 42, 43, 15, 4)) + Lines(10, 84, 100, 2)),
        new("ingang", "Ingang van een onderdeel", "Een paar onderwerpen die elk een eigen deel van de site zijn",
            "Een grote titel, een korte uitleg, en per onderwerp een ruime kaart met een echt stukje van wat erachter zit.",
            "De kaarten komen onder elkaar.",
            "EntryPage", typeof(EntryScreen),
            R("a", 10, 8, 84, 8) + Lines(10, 22, 70, 2) + Each([10, 83], x => R("d", x, 42, 67, 52, 5) + R("c", x, 42, 67, 26, 5) + Lines(x + 6, 76, 50, 2))),
        new("artikel", "Artikel", "Een verhaal",
            "Tekst in een regel die prettig leest. Een foto, citaat of vergelijking breekt uit de kolom: uitgelicht, breed of van rand tot rand.",
            "Alles wordt even breed als de tekst; alleen rand tot rand blijft dat.",
            "ArticlePage + Breakout", typeof(ArticleScreen),
            R("a", 45, 6, 58, 7) + Lines(45, 18, 70, 2) + R("c", 14, 32, 132, 26, 4) + Lines(45, 64, 70, 2) + R("c", 32, 78, 96, 10, 3) + Lines(45, 93, 70, 1)),
        new("hoofdstukken", "Artikel met hoofdstukken", "Een lange uitleg waarin je ook wilt kunnen opzoeken",
            "Kerncijfers boven, genummerde hoofdstukken, en een inhoudsopgave die naast de tekst blijft staan.",
            "De inhoudsopgave wordt een uitklapper boven de tekst.",
            "ArticlePage met Toc + Chapter", typeof(ChaptersScreen),
            R("a", 45, 6, 58, 7) + Lines(45, 18, 70, 2) + Lines(10, 36, 22, 5) + R("a", 45, 36, 6, 4) + Lines(45, 45, 80, 3) + R("c", 45, 65, 98, 10, 3) + R("a", 45, 80, 6, 4) + Lines(45, 89, 80, 2)),
        new("naast-elkaar", "Naast elkaar", "Beeld en tekst die bij elkaar horen",
            "Half om half of één deel ruimer. Wissel links en rechts af als er meer onder elkaar staan.",
            "Het eerste deel komt boven het tweede, ook als het op een groot scherm rechts staat.",
            "SideBySide", typeof(SideScreen),
            R("c", 10, 8, 66, 38, 4) + R("a", 84, 14, 40, 5) + Lines(84, 25, 62, 3) + R("a", 10, 60, 40, 5) + Lines(10, 71, 62, 3) + R("c", 84, 54, 66, 38, 4)),
        new("vergelijking", "Vergelijking", "Twee dingen om tussen te kiezen",
            "Per onderwerp een rij, zodat je ogen niet hoeven te zoeken. Eindig met een advies.",
            "Het onderwerp krijgt een eigen regel; de twee blijven naast elkaar.",
            "Comparison", typeof(CompareScreen),
            R("a", 10, 6, 60, 7) + R("d", 10, 24, 140, 66, 5) + R("c", 10, 24, 140, 14, 5) + Each([46, 62, 78], y => R("b", 16, y, 24, 3, 1) + Lines(50, y, 40, 2) + Lines(102, y, 40, 2))),
        new("werkvlak", "Werkvlak met zijkolom", "Iets om te gebruiken, met iets wat je ernaast nodig hebt",
            "Links het werk, rechts wat je steeds even bekijkt: een recept en zijn ingrediënten, een pasje en zijn stappen.",
            "Je kiest zelf wat er eerst komt. Bij een recept zijn dat de ingrediënten.",
            "WorkPage", typeof(WorkScreen),
            R("a", 10, 6, 60, 7) + Lines(10, 24, 86, 2) + R("c", 10, 40, 88, 30, 4) + Lines(10, 77, 86, 3) + R("d", 106, 24, 44, 60, 5) + Lines(112, 32, 32, 7)),
        new("detail", "Detailpagina met tabs", "Eén ding met verschillende kanten",
            "Beeld, naam en feiten boven, daaronder een tab per kant. Elke tab heeft een eigen adres.",
            "De foto wordt klein, de tabs schuiven zijwaarts.",
            "DetailPage", typeof(DetailScreen),
            R("c", 10, 8, 30, 30, 5) + R("a", 48, 12, 60, 7) + Lines(48, 25, 70, 2) + R("a", 10, 47, 22, 7, 3.5) + Each([35, 60], x => R("d", x, 47, 22, 7, 3.5)) + Lines(10, 63, 80, 5) + R("c", 100, 63, 50, 30, 4)),
        new("overzicht", "Overzicht", "Veel gelijke dingen om door te bladeren",
            "Kaarten als het beeld telt, rijen als de naam telt, een tijdlijn als de datum telt. Eén rij keuzes erboven.",
            "Kaarten komen onder elkaar; de keuzes breken af naar een tweede regel.",
            "OverviewPage", typeof(OverviewScreen),
            R("a", 10, 6, 50, 7) + R("d", 10, 19, 50, 7, 3.5) + Each([64, 87], x => R("c", x, 19, 20, 7, 3.5)) + Each([10, 58, 106], x => Each([34, 68], y => R("d", x, y, 43, 28, 4) + R("c", x, y, 43, 14, 4)))),
        new("zoeken", "Zoeken met filters", "Een grote verzameling waarin je iets zoekt",
            "Filters links, resultaten in het midden, en op een breed scherm het gekozen ding ernaast.",
            "De filters klappen in en zeggen hoeveel er aan staan. Het gekozen ding komt boven de resultaten.",
            "BrowsePage", typeof(BrowseScreen),
            R("a", 10, 6, 50, 7) + Lines(10, 24, 24, 3) + Lines(10, 48, 24, 3) + R("d", 42, 22, 62, 70, 4) + Each([29, 43, 57, 71], y => R("b", 48, y, 40, 3, 1) + R("b", 48, y + 5, 24, 2, 1)) + R("c", 110, 22, 40, 24, 4) + Lines(110, 54, 38, 5)),
        new("galerij", "Galerij", "Vooral foto's",
            "Een raster van vierkanten. Klik voor groot, met vorige en volgende.",
            "Twee naast elkaar.",
            "OverviewPage + Gallery", typeof(GalleryScreen),
            R("a", 10, 6, 50, 7) + Each([10, 46, 82, 118], x => Each([24, 60], y => R("c", x, y, 32, 32, 4)))),
        new("formulier", "Formulier", "Iets om in te vullen",
            "Eén kolom, velden die bij elkaar horen in een kaart. De knoppen blijven onderaan in beeld.",
            "De velden komen onder elkaar.",
            "FormPage", typeof(FormScreen),
            R("a", 45, 6, 50, 7) + R("d", 45, 20, 70, 34, 4) + R("c", 51, 27, 58, 7) + R("c", 51, 40, 27, 7) + R("c", 82, 40, 27, 7) + R("d", 45, 60, 70, 20, 4) + R("c", 51, 66, 58, 8) + R("a", 45, 87, 24, 8, 4) + R("d", 72, 87, 22, 8, 4)),
        new("beheer", "Beheer", "Een lijst om bij te houden, alleen voor jou",
            "Een tab per onderdeel, een lijst van wat er is, en één knop om iets toe te voegen.",
            "De tabs schuiven zijwaarts, de tabel wordt een lijst.",
            "AdminPage", typeof(AdminScreen),
            R("a", 10, 6, 22, 7, 3.5) + Each([35, 60], x => R("d", x, 6, 22, 7, 3.5)) + R("b", 10, 24, 46, 6) + R("a", 122, 23, 28, 8, 4) + R("d", 10, 38, 140, 54, 4) + Each([45, 57, 69, 81], y => R("b", 16, y, 50, 3, 1) + R("b", 90, y, 20, 3, 1) + R("c", 130, y - 2, 14, 7, 3))),
    ];
}
