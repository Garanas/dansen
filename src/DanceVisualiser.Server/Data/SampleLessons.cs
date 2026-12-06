using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Server.Data;

/// <summary>Example courses for a fresh development database (Data:SampleLessons), so the Lessons page has
/// something to show. Never added in production: there the administrator enters the real lessons.</summary>
internal static class SampleLessons
{
    public static void AddTo(DanceDb db)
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
                    Tip("basisstap", 1, TipRoles.Both, "voetwerk", "Stap klein: de voet landt onder je heup, niet ervoor.", now),
                    Tip("basisstap", 4, TipRoles.Both, "timing", "Op 4 en 8 rusten je voeten, niet je lichaam.", now),
                    Tip("zijwaartse-basis", 2, TipRoles.Both, "voetwerk", "Op 2 en 6 rol je het gewicht terug; de voet komt amper van de vloer.", now)),
                Lesson(2, new DateOnly(2026, 11, 12), "Rechtsdraai", ["rechtsdraai"],
                    Tip("rechtsdraai", 5, TipRoles.Follow, "houding", "Kijk zo lang mogelijk naar je partner en draai je hoofd als laatste.", now),
                    Tip("rechtsdraai", 5, TipRoles.Lead, "leiden", "Houd je eigen basis klein terwijl zij draait.", now)),
                Lesson(3, new DateOnly(2026, 11, 19), "Cross body lead", ["cross-body-lead", "basisstap"],
                    Tip("cross-body-lead", 3, TipRoles.Lead, "voetwerk", "Stap op 3 echt uit de lijn, anders loopt ze tegen je aan.", now),
                    Tip("cross-body-lead", 6, TipRoles.Follow, "timing", "Loop recht door; de draai komt pas op 6.", now)),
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
                    Tip("basisstap", 4, TipRoles.Both, "styling", "De heup volgt het gewicht; de tik op 4 en 8 komt uit de knie, op de bal van de voet.", now)),
                Lesson(2, new DateOnly(2026, 11, 14), "Box en contrabalans", ["box", "contrabalans"],
                    Tip("box", 3, TipRoles.Both, "voetwerk", "Houd de box klein: voor en achter is een halve voet.", now),
                    Tip("contrabalans", 2, TipRoles.Both, "houding", "Leun vanuit je enkels, armen lang; het evenwichtspunt komt achter je hielen.", now)),
            ],
        });
        db.SaveChanges();
    }

    private static Lesson Lesson(int number, DateOnly date, string title, List<string> figures, params Tip[] tips) =>
        new() { Number = number, Date = date, Title = title, Figures = figures, Tips = [.. tips] };

    private static Tip Tip(string figure, int count, string role, string category, string text, DateTimeOffset at) =>
        new() { Figure = figure, Count = count, Role = role, Category = category, Text = text, CreatedAt = at };
}
