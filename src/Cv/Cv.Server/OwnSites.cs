namespace Cv.Server;

/// <summary>Another site of the owner. The name of its house in Drawings/ and of its colour in site.css is <paramref name="Id"/>.</summary>
public sealed record OwnSite(string Id, string Name, string Address, string Text, bool Live)
{
    public string Host => new Uri(Address).Host;
}

public static class OwnSites
{
    public static readonly IReadOnlyList<OwnSite> All =
    [
        new("dansen", "Dansen", "https://dansen.jipwijnia.nl", "Mijn dansdagboek, met pasjes van salsa en bachata van bovenaf gezien, tel voor tel.", Live: true),
        // Set Live once kokkerellen.jipwijnia.nl runs on the VPS.
        new("koken", "Kokkerellen", "https://kokkerellen.jipwijnia.nl", "Mijn recepten, omgerekend naar het aantal eters en met een boodschappenlijst.", Live: false),
        new("vault", "Vault of FAForever", "https://vault.jipwijnia.nl", "Speel replays van Supreme Commander af, bekijk kaarten en zoek eenheden op. In het Engels.", Live: true),
    ];
}
