using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Sites.Server;

/// <summary>Once a day a consistent copy of the database (SQLite's <c>VACUUM INTO</c>, safe while the site
/// writes) in Data:Path/backups, the last <see cref="DatabaseBackup.Keep"/> kept. The image has no sqlite3 to make one
/// from outside; the VPS packs the newest copy with the photos and keeps it off the volume
/// (dance-backup.sh in jipwijnia-vps).</summary>
public sealed class DatabaseBackup<TDb>(IServiceScopeFactory scopes, Site site, string folder, ILogger<DatabaseBackup<TDb>> logger) : BackgroundService
    where TDb : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Not right at startup (migrations, and the tests' short-lived servers), then hourly: a day's
        // copy is made once, whenever the site runs that day.
        using PeriodicTimer timer = new(TimeSpan.FromHours(1));
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
            do
            {
                try
                {
                    using IServiceScope scope = scopes.CreateScope();
                    if (await DatabaseBackup.MakeAsync(scope.ServiceProvider.GetRequiredService<TDb>(), folder, site.Name, DateOnly.FromDateTime(DateTime.UtcNow), stoppingToken) is string made)
                    {
                        logger.LogInformation("Database backed up to {File}", made);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "Database backup failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}

public static class DatabaseBackup
{
    public const int Keep = 7;

    /// <summary>Makes the copy of <paramref name="day"/> unless it exists, and removes all but the newest
    /// <see cref="Keep"/>. Returns the new file, or null when there already was one.</summary>
    public static async Task<string?> MakeAsync(DbContext db, string folder, string name, DateOnly day, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"{name}-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db");
        if (File.Exists(file))
        {
            return null;
        }

        // Written under a temporary name first: a copy that exists is a complete one.
        string partial = file + ".deel";
        File.Delete(partial);
        await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", [partial], ct);
        File.Move(partial, file);

        foreach (string old in Directory.GetFiles(folder, $"{name}-*.db").Order(StringComparer.Ordinal).SkipLast(Keep))
        {
            File.Delete(old);
        }

        return file;
    }
}
