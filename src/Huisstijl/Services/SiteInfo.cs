namespace Huisstijl.Services;

/// <summary>A site that uses the house style. Id is its data-site, the name of its accent in the CSS.</summary>
/// <param name="Mark">The shapes of its logo, in a 24×24 box.</param>
/// <param name="Extra">What it adds to the house style, in its own app.css.</param>
public sealed record SiteInfo(string Id, string Name, string Accent, string About, string State, string Extra, string Mark)
{
    public static readonly IReadOnlyList<SiteInfo> All =
    [
        new("dansen", "Dansen", "Rood", "Een dagboek van lessen en feesten, en pasjes tel voor tel.", "Live",
            "Blauw voor de leider, roze voor de volger, en de dansvloer.",
            "<ellipse cx='8.5' cy='8.5' rx='3.2' ry='5.6' transform='rotate(-12 8.5 8.5)'/><ellipse cx='15.5' cy='15.5' rx='3.2' ry='5.6' transform='rotate(12 15.5 15.5)'/>"),
        new("koken", "Koken", "Groen", "Recepten om te zoeken en om te rekenen, met een boodschappenlijst.", "In aanbouw",
            "Afvinken in de keuken en de winkel, met grote raakvlakken.",
            "<path d='M2.5 11.5h19v1.6a7.5 7.5 0 0 1-7.5 7.5h-4a7.5 7.5 0 0 1-7.5-7.5z'/><rect x='1' y='7.7' width='22' height='2.3' rx='1.15'/><rect x='10.3' y='4' width='3.4' height='2.6' rx='1.2'/>"),
        new("gitaar", "Gitaar", "Oker", "Voor later: liedjes, akkoorden en oefeningen.", "Voorstel", "Nog niets.",
            "<path d='M12 21.5C8.5 18.5 3.5 12 3.5 7.5 3.5 4 7.5 2.5 12 2.5s8.5 1.5 8.5 5C20.5 12 15.5 18.5 12 21.5z'/>"),
        new("cv", "Cv", "Blauw", "Werk, projecten en gereedschap, en een blog.", "Live",
            "Een eigen stijl voor het cv en het gereedschap, met de stad en de treinen; de blog gebruikt de huisstijl.",
            "<circle cx='12' cy='7.5' r='4.7'/><path d='M3 21.5c0-5 4-8 9-8s9 3 9 8z'/>"),
    ];
}
