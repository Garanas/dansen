using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Server.Data;

/// <summary>Example courses, diary moments, people, a profile for a development database (Data:SampleLessons), so
/// every page has something to show. Each part is added when its table is empty. The personal texts are
/// made up. Never added in production: there the administrator enters the real ones.</summary>
internal static class SampleLessons
{
    public static void AddTo(DanceDb db)
    {
        AddCourses(db);
        AddDiary(db);
        AddProfile(db);
        db.SaveChanges();
        AddLocations(db);
        db.SaveChanges();
        AddMusic(db);
        db.SaveChanges();
        AddPeople(db);
        db.SaveChanges();
    }

    /// <summary>A made-up teacher, who gave the tips of the sample lessons, and a dance partner with a quote
    /// on the sample party.</summary>
    private static void AddPeople(DanceDb db)
    {
        if (db.People.Any())
        {
            return;
        }

        Person teacher = new() { Name = "Maria (voorbeeld)", Role = "docent" };
        Person partner = new() { Name = "Sam (voorbeeld)", Role = "danspartner" };
        db.People.AddRange(teacher, partner);
        foreach (Tip tip in db.Tips.Where(t => t.PersonId == null && t.Lessons.Any()))
        {
            tip.Person = teacher;
        }

        if (db.Moments.FirstOrDefault(m => m.Kind == MomentKinds.Party) is Moment party)
        {
            party.Tips.Add(new Tip
            {
                Kind = TipKinds.Quote,
                Text = "Een fout is gewoon een nieuwe figuur die je nog geen naam hebt gegeven.",
                Person = partner,
                Role = TipRoles.Both,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }
    }

    /// <summary>One public playlist, linked to the sample party. No picture: the seed makes no network calls.</summary>
    private static void AddMusic(DanceDb db)
    {
        if (db.Music.Any())
        {
            return;
        }

        MusicItem playlist = new()
        {
            Url = "https://open.spotify.com/playlist/37i9dQZF1DX7SeoIaFyTmA",
            Provider = MusicProviders.Spotify,
            Kind = MusicKinds.Playlist,
            Title = "Salsa Classics",
            Artist = "Spotify",
            Dance = "salsa-la",
            Tags = ["feest", "klassiekers"],
            Note = "Voorbeeld: de 1 is goed te horen, fijn om op te leren tellen.",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Music.Add(playlist);
        if (db.Moments.FirstOrDefault(m => m.Kind == MomentKinds.Party) is Moment party)
        {
            party.Music.Add(playlist);
        }
    }

    /// <summary>Two made-up places in Utrecht, linked to the sample courses and moments that have none.</summary>
    private static void AddLocations(DanceDb db)
    {
        if (db.Locations.Any())
        {
            return;
        }

        Location school = new() { Name = "Voorbeeldschool", City = "Utrecht", Latitude = 52.0894, Longitude = 5.1100 };
        Location cafe = new() { Name = "Salsacafé (voorbeeld)", City = "Utrecht", Latitude = 52.0928, Longitude = 5.1210 };
        db.Locations.AddRange(school, cafe);
        db.SaveChanges();

        foreach (Course course in db.Courses.Where(c => c.School == "Voorbeeldschool" && c.LocationId == null))
        {
            course.LocationId = school.Id;
        }

        foreach (Moment moment in db.Moments.Where(m => m.LocationId == null && m.Place == "Utrecht"))
        {
            moment.LocationId = moment.Kind == MomentKinds.Party ? cafe.Id : school.Id;
        }
    }

    private static void AddCourses(DanceDb db)
    {
        if (db.Courses.Any())
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Courses.Add(new Course
        {
            Name = "Salsa LA beginners 1",
            Dance = "salsa-la",
            School = "Voorbeeldschool",
            Description = "Voorbeeldcursus voor ontwikkeling.",
            Lessons =
            [
                Lesson(1, new DateOnly(2026, 11, 5), "Basis en zijwaarts", ["basisstap", "zijwaartse-basis"],
                    Tip("salsa-la", "basisstap", 1, TipRoles.Both, "voetwerk", "Stap klein: de voet landt onder je heup, niet ervoor.", now),
                    Tip("salsa-la", "basisstap", 4, TipRoles.Both, "timing", "Op 4 en 8 rusten je voeten, niet je lichaam.", now),
                    Tip("salsa-la", "zijwaartse-basis", 2, TipRoles.Both, "voetwerk", "Op 2 en 6 rol je het gewicht terug; de voet komt amper van de vloer.", now)),
                Lesson(2, new DateOnly(2026, 11, 12), "Rechtsdraai", ["rechtsdraai"],
                    Tip("salsa-la", "rechtsdraai", 5, TipRoles.Follow, "houding", "Kijk zo lang mogelijk naar je partner en draai je hoofd als laatste.", now),
                    Tip("salsa-la", "rechtsdraai", 5, TipRoles.Lead, "leiden", "Houd je eigen basis klein terwijl zij draait.", now)),
                Lesson(3, new DateOnly(2026, 11, 19), "Cross body lead", ["cross-body-lead", "basisstap"],
                    Tip("salsa-la", "cross-body-lead", 3, TipRoles.Lead, "voetwerk", "Stap op 3 echt uit de lijn, anders loopt ze tegen je aan.", now),
                    Tip("salsa-la", "cross-body-lead", 6, TipRoles.Follow, "timing", "Loop recht door; de draai komt pas op 6.", now)),
            ],
        });
        db.Courses.Add(new Course
        {
            Name = "Bachata beginners",
            Dance = "bachata",
            School = "Voorbeeldschool",
            Description = "Voorbeeldcursus voor ontwikkeling.",
            Lessons =
            [
                Lesson(1, new DateOnly(2026, 11, 7), "Basisstap", ["basisstap"],
                    Tip("bachata", "basisstap", 4, TipRoles.Both, "styling", "De heup volgt het gewicht; de tik op 4 en 8 komt uit de knie, op de bal van de voet.", now)),
                Lesson(2, new DateOnly(2026, 11, 14), "Box en contrabalans", ["box", "contrabalans"],
                    Tip("bachata", "box", 3, TipRoles.Both, "voetwerk", "Houd de box klein: voor en achter is een halve voet.", now),
                    Tip("bachata", "contrabalans", 2, TipRoles.Both, "houding", "Leun vanuit je enkels, armen lang; het evenwichtspunt komt achter je hielen.", now)),
            ],
        });
    }

    private static void AddDiary(DanceDb db)
    {
        if (db.Moments.Any())
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Moments.AddRange(
            new Moment
            {
                Slug = "2026-11-08-een-middag-alleen-maar-timing",
                Date = new DateOnly(2026, 11, 8),
                Kind = MomentKinds.Workshop,
                Place = "Utrecht",
                Title = "Een middag alleen maar timing",
                Text = "Drie uur lang klappen, tellen en stappen, zonder partner. Klappen op de 1, en dan ontdekken dat ik al weken op de 8 begon.\n\n"
                    + "Het hielp om de pauze op 4 en 8 echt als pauze te voelen: de voeten staan stil, het lichaam niet.",
                Dance = "salsa-la",
                Figures = ["basisstap"],
                CreatedAt = now,
            },
            new Moment
            {
                Slug = "2026-12-03-de-rechtsdraai-maar-dan-langzaam",
                Date = new DateOnly(2026, 12, 3),
                Kind = MomentKinds.Practice,
                Place = "thuis",
                Title = "De rechtsdraai, maar dan langzaam",
                Text = "Op halve snelheid de rechtsdraai afgespeeld op de vloer hier, eerst alleen de leider, toen alleen de volger.\n\n"
                    + "Na een kwartier ging de 5 vanzelf. Morgen op hele snelheid.",
                Dance = "salsa-la",
                Figures = ["rechtsdraai"],
                CreatedAt = now,
            },
            new Moment
            {
                Slug = "2026-12-05-mijn-eerste-salsafeest",
                Date = new DateOnly(2026, 12, 5),
                Kind = MomentKinds.Party,
                Place = "Utrecht",
                Title = "Mijn eerste salsafeest",
                Text = "Ik stond een half uur aan de kant voordat ik iemand durfde te vragen. Iedereen leek al jaren te dansen, en ik kende drie pasjes.\n\n"
                    + "De eerste dans was alleen basisstap. Bij de tweede probeerde ik een cross body lead, en die lukte: uit de lijn op 3, precies zoals in les 3.\n\n"
                    + "De rechtsdraai ging mis. Ik leidde hem op 6 in plaats van 5, dus mijn partner stond al stil toen ik begon. Daar ga ik deze week aan werken.\n\n"
                    + "Volgende keer durf ik eerder te vragen.",
                Dance = "salsa-la",
                Figures = ["cross-body-lead", "rechtsdraai"],
                CreatedAt = now,
            });

        // The tip that stuck, on the home page.
        db.SaveChanges();
        if (!db.Tips.Any(t => t.Featured) && db.Tips.FirstOrDefault(t => t.Text.StartsWith("Op 4 en 8")) is Tip tip)
        {
            tip.Featured = true;
        }
    }

    private static void AddProfile(DanceDb db)
    {
        if (db.Profiles.Any())
        {
            return;
        }

        db.Profiles.Add(new Profile
        {
            Name = "Jip",
            Headline = "Ik leer dansen, en ik schrijf het op",
            Intro = "In november begon ik met salsa en bachata. Wat in de les verteld wordt, ben ik de volgende dag kwijt, "
                + "dus zet ik het hier neer: tel voor tel, met waar mijn voeten heen moeten.",
            Facts = ["Danst sinds november 2026", "Salsa LA en bachata", "Meestal leider"],
        });
    }

    private static Lesson Lesson(int number, DateOnly date, string title, List<string> figures, params Tip[] tips) =>
        new() { Number = number, Date = date, Title = title, Figures = figures, Tips = [.. tips] };

    private static Tip Tip(string dance, string figure, int count, string role, string category, string text, DateTimeOffset at) =>
        new() { Dance = dance, Figure = figure, Count = count, Role = role, Category = category, Text = text, CreatedAt = at };
}
