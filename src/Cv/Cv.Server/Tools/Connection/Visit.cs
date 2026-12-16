using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Cv.Server.Tools.Connection;

/// <summary>What the server sees of this one request, to show it back. Nothing of it is kept: it goes into the page
/// and nowhere else. Behind Traefik the address comes from X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED).</summary>
public sealed class Visit
{
    /// <summary>Headers the visitor's browser did not send, or that are nobody else's business: added by the proxy in
    /// front of the site, or a secret.</summary>
    private static readonly string[] Hidden = ["Cookie", "Authorization", "X-Real-Ip", "Via", "Forwarded"];
    private static readonly string[] HiddenStarts = ["X-Forwarded-", "X-Original-"];

    private Visit(IPAddress? address, bool https, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        Address = address;
        Https = https;
        Headers = headers;
    }

    /// <summary>Null when there is none, as in the tests that run the server in memory.</summary>
    public IPAddress? Address { get; }

    public bool Https { get; }

    /// <summary>In the order the browser sent them.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; }

    /// <summary>The name of the address, from reverse DNS; null when there is none or the answer took too long.</summary>
    public string? Name { get; private set; }

    public string Text => Address?.ToString() ?? "onbekend";

    public string Family => Address?.AddressFamily switch
    {
        AddressFamily.InterNetwork => "IPv4",
        AddressFamily.InterNetworkV6 => "IPv6",
        _ => "onbekend",
    };

    /// <summary>The visitor sits on the same computer or network as the server: in development, or in the tests.</summary>
    public bool Local => Address is { } address && (IPAddress.IsLoopback(address) || IsPrivate(address));

    public string? Header(string name) => Headers.FirstOrDefault(header => header.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>The visit of this request, looked up once per request: the form and the story share the lookup.</summary>
    public static Task<Visit> OfAsync(HttpContext? context)
    {
        if (context is null)
        {
            return Task.FromResult(new Visit(null, false, []));
        }

        if (context.Items[typeof(Visit)] is not Task<Visit> lookup)
        {
            lookup = LookUpAsync(context);
            context.Items[typeof(Visit)] = lookup;
        }

        return lookup;
    }

    private static async Task<Visit> LookUpAsync(HttpContext context)
    {

        // Every visitor gets their own page: no cache may keep it.
        if (!context.Response.HasStarted)
        {
            context.Response.Headers.CacheControl = "no-store";
        }

        IPAddress? address = context.Connection.RemoteIpAddress;
        if (address is { IsIPv4MappedToIPv6: true })
        {
            address = address.MapToIPv4();
        }

        List<KeyValuePair<string, string>> headers = [.. context.Request.Headers
            .Where(header => !Hidden.Contains(header.Key, StringComparer.OrdinalIgnoreCase)
                && !HiddenStarts.Any(start => header.Key.StartsWith(start, StringComparison.OrdinalIgnoreCase)))
            .Select(header => KeyValuePair.Create(header.Key, header.Value.ToString()))];

        Visit visit = new(address, context.Request.IsHttps, headers);
        if (address is not null && !visit.Local)
        {
            try
            {
                IPHostEntry entry = await Dns.GetHostEntryAsync(address).WaitAsync(TimeSpan.FromSeconds(1.5), context.RequestAborted);
                visit.Name = entry.HostName == address.ToString() ? null : entry.HostName;
            }
            catch (Exception e) when (e is SocketException or TimeoutException or OperationCanceledException or ArgumentException)
            {
                // No name, or no answer in time: then there is none to show.
            }
        }

        return visit;
    }

    /// <summary>The languages of Accept-Language, most wanted first: "nl-NL,nl;q=0.9,en;q=0.8" gives nl-NL (1), nl (0.9),
    /// en (0.8). Without a q the weight is 1.</summary>
    public static IReadOnlyList<(string Language, double Weight)> Languages(string acceptLanguage)
    {
        List<(string, double)> languages = [];
        foreach (string piece in acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = piece.Split(';', StringSplitOptions.TrimEntries);
            double weight = 1;
            foreach (string part in parts.Skip(1))
            {
                if (part.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(part[2..], NumberStyles.Float, CultureInfo.InvariantCulture, out double q))
                {
                    weight = q;
                }
            }

            languages.Add((parts[0], weight));
        }

        return [.. languages.OrderByDescending(language => language.Item2)];
    }

    /// <summary>10/8, 172.16/12, 192.168/16, link-local, and IPv6's unique local fc00::/7 and link-local fe80::/10.</summary>
    private static bool IsPrivate(IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetwork
            ? bytes[0] == 10 || (bytes[0] == 172 && (bytes[1] & 0xF0) == 16) || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254)
            : (bytes[0] & 0xFE) == 0xFC || address.IsIPv6LinkLocal;
    }
}
