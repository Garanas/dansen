using System.Collections.Concurrent;

namespace Cv.Server.Blog;

/// <summary>The code of every permalink in the blog that has been fetched. Until it is here, a post shows a link to
/// GitHub in its place.</summary>
public sealed class Snippets
{
    private readonly ConcurrentDictionary<Permalink, string> code = new();
    private int version;

    /// <summary>Goes up whenever code arrives, so a post rendered before it is rendered again.</summary>
    public int Version => Volatile.Read(ref version);

    public string? Find(Permalink link) => code.GetValueOrDefault(link);

    internal void Add(Permalink link, string text)
    {
        code[link] = text;
        Interlocked.Increment(ref version);
    }
}

/// <summary>Fetches the code of every permalink from GitHub once the server runs, without holding up the start.
/// What fails is tried again later, less and less often; nothing is fetched twice.</summary>
public sealed class SnippetFetcher(Posts posts, Snippets snippets, IHttpClientFactory clients, ILogger<SnippetFetcher> log) : BackgroundService
{
    public const string Client = "github";

    /// <summary>A file bigger than this is not read.</summary>
    private const int MaxBytes = 1 << 20;

    private static readonly TimeSpan[] Waits = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2), TimeSpan.FromHours(6)];

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        try
        {
            await FetchAsync(stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The server stops.
        }
    }

    private async Task FetchAsync(CancellationToken stopping)
    {
        List<Permalink> missing = [.. posts.All.SelectMany(post => post.Snippets).Distinct()];
        for (int attempt = 0; missing.Count > 0; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(Waits[Math.Min(attempt - 1, Waits.Length - 1)], stopping);
            }

            HttpClient client = clients.CreateClient(Client);
            foreach (IGrouping<string, Permalink> file in missing.GroupBy(link => link.Raw).ToList())
            {
                try
                {
                    string text = await ReadAsync(client, file.Key, stopping);
                    foreach (Permalink link in file)
                    {
                        snippets.Add(link, link.Cut(text));
                        missing.Remove(link);
                    }
                }
                catch (Exception e) when (e is HttpRequestException or InvalidDataException or TaskCanceledException && !stopping.IsCancellationRequested)
                {
                    log.LogWarning("Code van GitHub niet opgehaald ({Address}): {Problem}", file.Key, e.Message);
                }
            }
        }
    }

    private static async Task<string> ReadAsync(HttpClient client, string address, CancellationToken stopping)
    {
        using HttpResponseMessage response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, stopping);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxBytes)
        {
            throw new InvalidDataException("het bestand is groter dan 1 MB.");
        }

        string text = await response.Content.ReadAsStringAsync(stopping);
        return text.Length <= MaxBytes ? text : throw new InvalidDataException("het bestand is groter dan 1 MB.");
    }
}
