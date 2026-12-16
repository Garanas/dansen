using Huisstijl.Examples.Elements;

namespace Huisstijl.Services;

/// <summary>One shared element: when to use it and a working example. Bare: the example fills its box.</summary>
public sealed record Element(string Id, string Title, string Use, Type Example, bool Bare = false);

/// <summary>A page under /elementen.</summary>
public sealed record ElementGroup(string Id, string Title, string About, IReadOnlyList<Element> Elements)
{
    public static readonly IReadOnlyList<ElementGroup> All =
    [
        new("basis", "Basis", "Koppen, tekst, lijsten, citaten, code en iconen.",
        [
            new("koppen", "Koppen", "Eén h1 per pagina. Sla geen niveau over; kies de grootte met een klasse als dat nodig is.", typeof(HeadingsExample)),
            new("tekst", "Tekst", "Gewone tekst is inkt. Grijs is voor wat je mag overslaan, nooit voor iets wat je moet weten.", typeof(TextExample)),
            new("lijsten", "Lijsten", "In een verhaal (class story) krijgen gewone lijsten vanzelf hun opmaak.", typeof(ListsExample)),
            new("citaat", "Citaat", "Klein tussen de tekst, of groot als rustpunt. Noem wie het zei.", typeof(QuoteExample)),
            new("code", "Code", "Noem de taal. Lange regels schuiven opzij in plaats van af te breken; regelnummers alleen als de tekst ernaar verwijst.", typeof(CodeExample)),
            new("iconen", "Iconen", "Altijd met woorden erbij, of met een aria-label op de knop.", typeof(IconsExample)),
        ]),
        new("acties", "Acties", "Knoppen en keuzes: iets wat er gebeurt als je klikt.",
        [
            new("knoppen", "Knoppen", "Eén gevulde knop per scherm: wat je meestal wilt. De tekst zegt wat er gebeurt: \"Bewaar recept\", niet \"OK\".", typeof(ButtonsExample)),
            new("ronde-knoppen", "Ronde knoppen", "Voor een icoon dat iedereen kent, als er geen ruimte is voor woorden.", typeof(RoundButtonsExample)),
            new("delen", "Delen", "Opent het deelmenu van de telefoon; op een computer kopieert het de link.", typeof(ShareExample)),
            new("keuzes", "Keuzes", "Een schakelaar als er precies één geldt, pillen als je er meer mag kiezen.", typeof(ChoicesExample)),
        ]),
        new("navigatie", "Navigatie", "Waar je bent en waar je heen kunt.",
        [
            new("kop", "Kop", "Logo, hoogstens vijf links, en licht of donker. Op een telefoon schuift het menu zijwaarts.", typeof(HeaderExample), Bare: true),
            new("voet", "Voet", "Waar de site over gaat en alle pagina's op een rij.", typeof(FooterExample), Bare: true),
            new("kruimelpad", "Kruimelpad", "Op elke pagina die niet in het menu staat. Rechts past één actie, zoals Delen.", typeof(BreadcrumbsExample)),
            new("tabs", "Tabs", "De kanten van één ding. Elke tab heeft een eigen adres.", typeof(TabsExample)),
            new("vorige-volgende", "Vorige en volgende", "Onder een verhaal dat bij een reeks hoort.", typeof(PagerExample)),
        ]),
        new("formulieren", "Formulieren", "Iets invullen. Elk veld heeft een label dat blijft staan.",
        [
            new("velden", "Velden", "Een hint staat onder het veld, niet erin: tekst in een veld verdwijnt zodra je typt.", typeof(FieldsExample)),
            new("fouten", "Fouten", "Bij het veld zelf, met wat je eraan kunt doen.", typeof(FieldErrorsExample)),
            new("vinkjes", "Vinkjes en schuif", "Een vinkje gaat meteen in. Een schuif is voor ongeveer, een getal voor precies.", typeof(ChecksExample)),
            new("zoeken", "Zoeken", "Zoekt terwijl je typt.", typeof(SearchExample)),
            new("foto-kiezen", "Foto kiezen", "Laat de gekozen foto zien, met een weg terug. Het uploaden zelf doet de site.", typeof(FilePickExample)),
        ]),
        new("inhoud", "Inhoud", "Kaarten, lijsten, foto's en cijfers.",
        [
            new("kaart", "Kaart", "Houdt bij elkaar wat bij elkaar hoort. Zet geen kaart in een kaart.", typeof(CardExample)),
            new("linkkaart", "Linkkaart", "De hele kaart is de link. Laat een echt stukje zien van wat erachter zit.", typeof(LinkCardExample)),
            new("badges", "Badges en feiten", "Korte kenmerken. Meer dan vijf? Dan is het een lijst.", typeof(BadgesExample)),
            new("kerncijfers", "Kerncijfers", "Hoogstens vier, met een label dat zegt wat je ziet.", typeof(StatsExample)),
            new("gegevens", "Gegevens", "Naam en waarde onder elkaar.", typeof(PairsExample)),
            new("uitgelicht", "Uitgelichte alinea", "De ene alinea om te onthouden. Eén per hoofdstuk.", typeof(CalloutExample)),
            new("stappen", "Stappen", "Als de volgorde ertoe doet.", typeof(StepsExample)),
            new("tijdlijn", "Tijdlijn", "Wat er wanneer gebeurde, het nieuwste boven.", typeof(TimelineExample)),
            new("rijen", "Rijen", "Veel gelijke dingen waarvan vooral de naam telt.", typeof(RowsExample)),
            new("tabel", "Tabel", "Om te vergelijken. Met as-list wordt hij op een telefoon een lijst.", typeof(TableExample)),
            new("uitklapper", "Uitklapper", "Extra uitleg voor wie het wil. Verstop niets wat iedereen nodig heeft.", typeof(FoldExample)),
            new("foto", "Foto", "Een vaste verhouding, zodat de tekst niet verspringt.", typeof(PhotoExample)),
            new("galerij", "Galerij", "Klik voor groot, met vorige en volgende.", typeof(GalleryExample)),
            new("schuifrij", "Schuifrij", "Voor extra's. De volgende kaart is half te zien, zodat je weet dat er meer is.", typeof(ScrollRowExample)),
        ]),
        new("meldingen", "Meldingen", "Wat de site te zeggen heeft: gelukt, mis, leeg of bijna klaar.",
        [
            new("meldingen", "Melding", "Blijft staan zolang het geldt. De kleur heeft een icoon en woorden naast zich.", typeof(NoticesExample)),
            new("leeg", "Leeg", "Vertelt wat hier hoort en hoe het er komt.", typeof(EmptyExample)),
            new("laden", "Laden", "Verschijnt pas na een kwart seconde. Een site kan een eigen tekening meegeven.", typeof(LoadingExample)),
            new("doodlopend", "Doodlopende pagina", "Niet gevonden, mislukt of geen verbinding: altijd met een weg verder.", typeof(ProblemExample)),
            new("dialoog", "Dialoog", "Voor iets kleins waarbij je de pagina wilt blijven zien.", typeof(DialogExample)),
            new("bevestigen", "Bevestigen", "Alleen voor wat je niet kunt terugdraaien. De knop zegt wat er gebeurt.", typeof(ConfirmExample)),
        ]),
    ];
}
