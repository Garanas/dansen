using System.Globalization;
using System.Text.RegularExpressions;

namespace Koken.Server.Data;

/// <summary>Example recipes for Development (Data:SampleRecipes), only into a database without recipes.</summary>
public static partial class SampleRecipes
{
    public static void AddTo(KokenDb db)
    {
        if (db.Recipes.Any() || db.Ingredients.Any())
        {
            return;
        }

        Dictionary<string, Ingredient> ingredients = Ingredients().ToDictionary(i => i.Name);
        Dictionary<string, Unit> units = db.Units.ToDictionary(u => u.Name);
        Dictionary<string, Tool> tools = [];
        db.Recipes.AddRange(Recipes(text => Line(text, ingredients, units), name => tools.TryGetValue(name, out Tool? tool) ? tool : tools[name] = new Tool { Name = name }));
        db.SaveChanges();
    }

    /// <summary>"600 g boerenkool (gesneden)"; without a number it is to taste, without a unit it is pieces.</summary>
    private static RecipeIngredient Line(string text, Dictionary<string, Ingredient> ingredients, Dictionary<string, Unit> units)
    {
        Match match = LinePattern().Match(text);
        bool counted = match.Groups["amount"].Success;
        string rest = match.Groups["rest"].Value;
        string first = rest.Split(' ')[0];
        Unit? unit = counted ? units.GetValueOrDefault(first) : null;
        return new RecipeIngredient
        {
            Amount = counted ? double.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture) : null,
            Unit = unit,
            Ingredient = ingredients[unit is null ? rest : rest[(first.Length + 1)..]],
            Note = match.Groups["note"].Value,
        };
    }

    [GeneratedRegex(@"^(?:(?<amount>[0-9.]+) )?(?<rest>[^(]+?)(?: \((?<note>.+)\))?$")]
    private static partial Regex LinePattern();

    private static List<Ingredient> Ingredients() =>
    [
        new() { Name = "aardappel", Plural = "aardappelen", Aisle = "Groente & fruit" },
        new() { Name = "boerenkool", Plural = "boerenkool", Aisle = "Groente & fruit" },
        new() { Name = "rookworst", Plural = "rookworsten", Aisle = "Vlees, vis & vega" },
        new() { Name = "melk", Plural = "melk", Aisle = "Zuivel & eieren" },
        new() { Name = "boter", Plural = "boter", Aisle = "Zuivel & eieren" },
        new() { Name = "mosterd", Plural = "mosterd", Aisle = "Kruiden & sauzen" },
        new() { Name = "ei", Plural = "eieren", Aisle = "Zuivel & eieren" },
        new() { Name = "ui", Plural = "uien", Aisle = "Groente & fruit" },
        new() { Name = "olijfolie", Plural = "olijfolie", Aisle = "Houdbaar" },
        new() { Name = "zout", Plural = "zout", Aisle = "Kruiden & sauzen" },
        new() { Name = "bloem", Plural = "bloem", Aisle = "Houdbaar" },
        new() { Name = "havermout", Plural = "havermout", Aisle = "Brood & ontbijt" },
        new() { Name = "appel", Plural = "appels", Aisle = "Groente & fruit" },
        new() { Name = "kaneel", Plural = "kaneel", Aisle = "Kruiden & sauzen", Herb = true },
        new() { Name = "honing", Plural = "honing", Aisle = "Brood & ontbijt" },
        new() { Name = "tomaat", Plural = "tomaten", Aisle = "Groente & fruit" },
        new() { Name = "knoflook", Plural = "knoflook", Aisle = "Groente & fruit" },
        new() { Name = "crème fraîche", Plural = "crème fraîche", Aisle = "Zuivel & eieren" },
        new() { Name = "basilicum", Plural = "basilicum", Aisle = "Groente & fruit", Herb = true },
        new() { Name = "kikkererwten", Plural = "kikkererwten", Aisle = "Houdbaar" },
        new() { Name = "tahin", Plural = "tahin", Aisle = "Houdbaar" },
        new() { Name = "citroen", Plural = "citroenen", Aisle = "Groente & fruit" },
        new() { Name = "komijn", Plural = "komijn", Aisle = "Kruiden & sauzen", Herb = true },
        new() { Name = "banaan", Plural = "bananen", Aisle = "Groente & fruit" },
        new() { Name = "suiker", Plural = "suiker", Aisle = "Houdbaar" },
        new() { Name = "bakpoeder", Plural = "bakpoeder", Aisle = "Houdbaar" },
        new() { Name = "rode linzen", Plural = "rode linzen", Aisle = "Houdbaar" },
        new() { Name = "kokosmelk", Plural = "kokosmelk", Aisle = "Houdbaar" },
        new() { Name = "currypasta", Plural = "currypasta", Aisle = "Kruiden & sauzen" },
        new() { Name = "spinazie", Plural = "spinazie", Aisle = "Groente & fruit" },
        new() { Name = "rijst", Plural = "rijst", Aisle = "Houdbaar" },
        new() { Name = "stroop", Plural = "stroop", Aisle = "Brood & ontbijt" },
    ];

    private static List<Recipe> Recipes(Func<string, RecipeIngredient> line, Func<string, Tool> tool)
    {
        List<Recipe> recipes =
        [
            New("Boerenkoolstamppot", "boerenkoolstamppot", "Met rookworst en een kuiltje jus.", "diner", ["hoofdgerecht"], 4, 40,
                [
                    "1.2 kg aardappel (kruimig, geschild)",
                    "600 g boerenkool (gesneden)",
                    "1 rookworst",
                    "150 ml melk",
                    "50 g boter",
                    "1 el mosterd",
                    "zout",
                ],
                [
                    "Snijd de aardappels in gelijke stukken en zet ze net onder water op het vuur.",
                    "Leg de boerenkool erop en kook alles in 20 minuten gaar, met het deksel op de pan.",
                    "Warm de rookworst in een pan water dat net niet kookt, ongeveer 15 minuten.",
                    "Giet af en stamp met warme melk, boter en mosterd. Proef en maak op smaak met zout.",
                ], "grote pan", "pureestamper"),
            New("Spaanse tortilla", "spaanse-tortilla", "Aardappel, ei en ui. Koud net zo lekker.", "lunch", ["hoofdgerecht", "bijgerecht", "vegetarisch"], 4, 45,
                [
                    "600 g aardappel (vastkokend)",
                    "6 ei",
                    "1 ui",
                    "100 ml olijfolie",
                    "zout",
                ],
                [
                    "Snijd de aardappels en de ui in dunne plakjes.",
                    "Gaar ze in 20 minuten zacht in de olijfolie, op laag vuur. Ze mogen niet bruin worden.",
                    "Laat uitlekken en meng met de geklopte eieren en zout. Wacht 10 minuten.",
                    "Bak de tortilla 5 minuten, keer hem met een bord en bak de andere kant 3 minuten.",
                ], "koekenpan"),
            New("Pannenkoeken", "pannenkoeken", "Ongeveer tien stuks, met stroop.", "lunch", ["hoofdgerecht", "vegetarisch"], 4, 35,
                [
                    "250 g bloem",
                    "500 ml melk",
                    "2 ei",
                    "40 g boter",
                    "1 snufje zout",
                    "stroop (voor erbij)",
                ],
                [
                    "Klop de bloem met de helft van de melk tot een glad beslag. Klop de eieren, het zout en de rest van de melk erdoor.",
                    "Laat een klontje boter bruisen in een hete koekenpan.",
                    "Schep er een dunne laag beslag in en bak beide kanten goudbruin.",
                ], "garde", "koekenpan"),
            New("Havermout met appel", "havermout-met-appel", "Warm, met kaneel en honing.", "ontbijt", ["vegetarisch"], 2, 10,
                [
                    "100 g havermout",
                    "400 ml melk",
                    "1 appel",
                    "1 tl kaneel",
                    "1 el honing",
                ],
                [
                    "Breng de melk met de havermout en kaneel zachtjes aan de kook.",
                    "Roer 5 minuten tot het dik is.",
                    "Verdeel over kommen met de appel in partjes en de honing.",
                ]),
            New("Tomatensoep", "tomatensoep", "Van verse tomaten, met een lepel crème fraîche.", "lunch", ["voorgerecht", "vegetarisch"], 4, 40,
                [
                    "1 kg tomaat (in stukken)",
                    "2 ui (gesnipperd)",
                    "2 teen knoflook",
                    "2 el olijfolie",
                    "4 el crème fraîche",
                    "basilicum",
                ],
                [
                    "Fruit de ui en knoflook 5 minuten in de olijfolie.",
                    "Voeg de tomaten toe met een halve liter water en laat 20 minuten pruttelen.",
                    "Pureer, proef en serveer met crème fraîche en basilicum.",
                ], "grote pan", "staafmixer"),
            New("Hummus", "hummus", "Voor op brood of bij de borrel.", "snack", ["bijgerecht", "vegetarisch"], 6, 10,
                [
                    "1 blik kikkererwten (uitgelekt)",
                    "3 el tahin",
                    "1 citroen (het sap)",
                    "1 teen knoflook",
                    "3 el olijfolie",
                    "1 tl komijn",
                    "zout",
                ],
                [
                    "Draai alles behalve de olie glad in de keukenmachine.",
                    "Schenk de olie er al draaiend bij. Te dik? Voeg een scheut water toe.",
                ], "keukenmachine"),
            New("Bananenbrood", "bananenbrood", "Voor bananen die te rijp zijn om zo te eten.", "overig", ["nagerecht", "vegetarisch"], 8, 70,
                [
                    "3 banaan (heel rijp)",
                    "200 g bloem",
                    "100 g suiker",
                    "100 g boter (gesmolten)",
                    "2 ei",
                    "2 tl bakpoeder",
                ],
                [
                    "Verwarm de oven voor op 175 graden en vet een cakevorm in.",
                    "Prak de bananen en meng met suiker, boter en eieren. Spatel de bloem en het bakpoeder erdoor.",
                    "Bak 55 minuten. Een prikker in het midden moet er droog uitkomen.",
                ], "cakevorm", "mengkom"),
            New("Linzencurry", "linzencurry", "Uit de voorraadkast, met verse spinazie.", "diner", ["hoofdgerecht", "vegetarisch"], 4, 30,
                [
                    "300 g rode linzen",
                    "1 blik kokosmelk",
                    "1 ui",
                    "2 teen knoflook",
                    "2 el currypasta",
                    "200 g spinazie",
                    "300 g rijst",
                ],
                [
                    "Fruit de ui en knoflook, bak de currypasta een minuut mee.",
                    "Voeg de linzen, kokosmelk en 4 dl water toe en kook 15 minuten.",
                    "Roer de spinazie erdoor tot hij slinkt. Serveer met de rijst.",
                ]),
        ];
        recipes[0].Story = """
            Dit is een voorbeeld van een verhaal bij een recept. Boerenkool smaakt het best na de eerste nachtvorst, dus dit staat pas op tafel als de ramen 's ochtends wit zijn.

            Stamp niet te lang: een paar stukjes aardappel horen erin. Het kuiltje voor de jus maak je met de bolle kant van een lepel.
            """.ReplaceLineEndings("\n");
        recipes[0].Steps[2].Optional = true;
        recipes[0].Steps.Add(new RecipeStep { Text = "Over? Bak er de volgende dag koekjes van in de koekenpan.", Tip = true, Position = 5 });
        return recipes;

        Recipe New(string title, string slug, string intro, string category, List<string> labels, int servings, int minutes, string[] lines, string[] steps, params string[] tools)
        {
            Recipe recipe = new()
            {
                Title = title,
                Slug = slug,
                Intro = intro,
                Category = category,
                Labels = labels,
                Servings = servings,
                Minutes = minutes,
                CreatedAt = DateTimeOffset.UtcNow,
                Lines = [.. lines.Select(line)],
                Steps = [.. steps.Select(text => new RecipeStep { Text = text })],
                Tools = [.. tools.Select((name, i) => new RecipeTool { Tool = tool(name), Position = i + 1 })],
            };
            Number(recipe.Lines);
            Number(recipe.Steps);
            return recipe;
        }
    }

    private static void Number(IEnumerable<IRecipePart> parts)
    {
        foreach ((int index, IRecipePart part) in parts.Index())
        {
            part.Position = index + 1;
        }
    }
}
