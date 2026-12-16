using DanceVisualiser.Server.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Sites.Server;

namespace DanceVisualiser.Server.Tests;

/// <summary>The daily copy of the database: complete, once a day, the last week kept.</summary>
[TestClass]
public sealed class BackupTests
{
    private string dataPath = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public void Start()
    {
        dataPath = Path.Combine(Path.GetTempPath(), "dansen-tests", Guid.NewGuid().ToString("N"));
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
        });
    }

    [TestCleanup]
    public void Stop()
    {
        factory.Dispose();
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [TestMethod]
    public async Task ACopyHoldsTheDataAndIsMadeOnceADay()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        DanceDb db = scope.ServiceProvider.GetRequiredService<DanceDb>();
        db.Courses.Add(new Course { Name = "Salsa voor beginners", Dance = "salsa-la", School = "", Description = "" });
        await db.SaveChangesAsync();

        string folder = Path.Combine(dataPath, "backups");
        string? made = await DatabaseBackup.MakeAsync(db, folder, "dansen", new DateOnly(2026, 12, 6), CancellationToken.None);
        Assert.AreEqual(Path.Combine(folder, "dansen-2026-12-06.db"), made);
        Assert.IsNull(await DatabaseBackup.MakeAsync(db, folder, "dansen", new DateOnly(2026, 12, 6), CancellationToken.None), "one copy a day");

        using SqliteConnection copy = new($"Data Source={made};Mode=ReadOnly;Pooling=False");
        copy.Open();
        using SqliteCommand count = copy.CreateCommand();
        count.CommandText = "SELECT Name FROM Courses";
        Assert.AreEqual("Salsa voor beginners", count.ExecuteScalar());
    }

    [TestMethod]
    public async Task OnlyTheLastWeekIsKept()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        DanceDb db = scope.ServiceProvider.GetRequiredService<DanceDb>();
        string folder = Path.Combine(dataPath, "backups");

        for (int day = 1; day <= DatabaseBackup.Keep + 3; day++)
        {
            await DatabaseBackup.MakeAsync(db, folder, "dansen", new DateOnly(2026, 11, day), CancellationToken.None);
        }

        string[] kept = [.. Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
        Assert.AreEqual(DatabaseBackup.Keep, kept.Length);
        Assert.AreEqual("dansen-2026-11-04.db", kept[0]);
        Assert.AreEqual("dansen-2026-11-10.db", kept[^1]);
    }
}
