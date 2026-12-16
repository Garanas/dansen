using Koken.Recipes;

namespace Koken.Server.Data;

/// <summary>The units a new database begins with, in production too: without them no recipe can be written.
/// Others ("bosje", "plak") are added on the site.</summary>
public static class StartUnits
{
    public static void AddTo(KokenDb db)
    {
        if (db.Units.Any())
        {
            return;
        }

        db.Units.AddRange(
            New("g", "g", UnitKinds.Weight, 1),
            New("kg", "kg", UnitKinds.Weight, 1000),
            New("ml", "ml", UnitKinds.Volume, 1),
            New("dl", "dl", UnitKinds.Volume, 100),
            New("l", "l", UnitKinds.Volume, 1000),
            New("el", "el", UnitKinds.Volume, 15),
            New("tl", "tl", UnitKinds.Volume, 5),
            New("teen", "tenen", UnitKinds.Count, null),
            New("blik", "blikken", UnitKinds.Count, null),
            New("snufje", "snufjes", UnitKinds.Count, null));
        db.SaveChanges();
    }

    private static Unit New(string name, string plural, string kind, double? factor) =>
        new() { Name = name, Plural = plural, Kind = kind, Factor = factor };
}
