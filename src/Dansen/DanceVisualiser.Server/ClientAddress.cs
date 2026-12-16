using System.Net;
using System.Net.Sockets;

namespace DanceVisualiser.Server;

/// <summary>Who is knocking, for the sign-in rate limit.</summary>
public static class ClientAddress
{
    /// <summary>An IPv4 address as it is; an IPv6 address by its /64 network, which one household or one
    /// server usually gets whole: counted per address, its 2^64 addresses would each get ten tries.</summary>
    public static string PartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        byte[] bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }
}
