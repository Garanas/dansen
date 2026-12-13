using DanceVisualiser.Server.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DanceVisualiser.Server.Tests;

/// <summary>Migrations on a database that already holds lessons, as the one on the server does.</summary>
[TestClass]
public sealed class MigrationTests
{
    private string path = "";

    [TestInitialize]
    public void Start() => path = Path.Combine(Path.GetTempPath(), "dansen-tests", $"{Guid.NewGuid():N}.db");

    [TestCleanup]
    public void Stop()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(path);
    }

    [TestMethod]
    public void TipsKeepTheirLessonAndGetItsDanceWhenTheyStandOnTheirOwn()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        DbContextOptions<DanceDb> options = new DbContextOptionsBuilder<DanceDb>().UseSqlite($"Data Source={path}").Options;

        // The database as it was before SharedTips: each tip belongs to one lesson.
        using (DanceDb db = new(options))
        {
            db.GetService<IMigrator>().Migrate("20261206191658_Music");
            db.Database.ExecuteSqlRaw("""
                INSERT INTO Courses (Id, Name, Dance, School, Description) VALUES (1, 'Salsa 1', 'salsa-la', '', ''), (2, 'Bachata 1', 'bachata', '', '');
                INSERT INTO Lessons (Id, CourseId, Number, Date, Title, Notes, Figures) VALUES
                    (10, 1, 1, '2026-11-05', 'Basis', '', '["basisstap"]'),
                    (20, 2, 1, '2026-11-07', 'Basis', '', '[]');
                INSERT INTO Tips (Id, LessonId, Figure, Count, Role, Category, Text, Featured, CreatedAt) VALUES
                    (100, 10, 'basisstap', 1, 'beide', 'houding', 'Stap klein.', 1, '2026-11-05 20:00:00+00:00'),
                    (101, 10, NULL, NULL, 'leider', '', 'Kijk op.', 0, '2026-11-05 20:01:00+00:00'),
                    (200, 20, 'basisstap', 4, 'beide', 'styling', 'Heup volgt.', 0, '2026-11-07 20:00:00+00:00');
                """);
        }

        using (DanceDb db = new(options))
        {
            db.Database.Migrate();

            List<Tip> tips = db.Tips.Include(t => t.Lessons).OrderBy(t => t.Id).ToList();
            Assert.AreEqual(3, tips.Count);
            CollectionAssert.AreEqual(new[] { 10, 10, 20 }, tips.Select(t => t.Lessons.Single().Id).ToArray());
            CollectionAssert.AreEqual(new[] { "salsa-la", "salsa-la", "bachata" }, tips.Select(t => t.Dance).ToArray());
            Assert.IsTrue(tips.All(t => t.Kind == "tip" && t.PersonId is null));

            Tip first = tips[0];
            Assert.AreEqual(("basisstap", 1, "beide", "houding", "Stap klein.", true), (first.Figure, first.Count, first.Role, first.Category, first.Text, first.Featured));
        }
    }
}
