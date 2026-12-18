using System.Net;
using System.Net.Sockets;

namespace Suwstocks.Server.Research;

internal static class PublicAddresses
{
    public static bool IsPublic(IPAddress address)
    {
        var seen = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        if (IPAddress.IsLoopback(seen) || seen.Equals(IPAddress.Any) || seen.Equals(IPAddress.IPv6Any))
        {
            return false;
        }
        if (seen.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return !seen.IsIPv6LinkLocal && !seen.IsIPv6SiteLocal && !seen.IsIPv6UniqueLocal && !seen.IsIPv6Multicast;
        }
        var bytes = seen.GetAddressBytes();
        return bytes[0] switch
        {
            0 or 10 or 127 or >= 224 => false,
            100 => bytes[1] is < 64 or > 127,
            169 => bytes[1] != 254,
            172 => bytes[1] is < 16 or > 31,
            192 => bytes[1] != 168,
            _ => true,
        };
    }

    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var throughProxy = !string.Equals(host, context.InitialRequestMessage.RequestUri?.IdnHost, StringComparison.OrdinalIgnoreCase);
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        var chosen = addresses.FirstOrDefault(address => throughProxy || IsPublic(address))
            ?? throw new HttpRequestException($"{host} is not a public address");
        Socket? socket = new(chosen.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(chosen, context.DnsEndPoint.Port, cancellationToken);
            var stream = new NetworkStream(socket, ownsSocket: true);
            socket = null;
            return stream;
        }
        finally
        {
            socket?.Dispose();
        }
    }
}
