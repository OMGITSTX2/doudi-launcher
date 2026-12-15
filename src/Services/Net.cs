using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace DoudiLauncher.Services;

/// <summary>
/// The HTTP settings of the launcher. Two things make it steady on this PC:
/// an IPv4 address is tried first, because some PCs refuse the IPv6 one with a socket
/// error, and a call that fails is tried once more.
/// </summary>
public static class Net
{
    public static HttpClient Create(TimeSpan timeout)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            ConnectCallback = ConnectAsync,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            SslOptions = { CertificateRevocationCheckMode = X509RevocationMode.NoCheck },
        };

        var client = new HttpClient(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DoudiLauncher/1.0");
        return client;
    }

    /// <summary>Reads a URL. It is tried twice, 400 ms apart, then it gives a plain message.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, string url,
        HttpCompletionOption option, CancellationToken token)
    {
        Exception? last = null;

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                return await client.SendAsync(request, option, token);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException)
            {
                last = ex;
            }

            if (attempt == 1) await Task.Delay(400, token);
        }

        throw new HttpRequestException(
            "Cannot reach " + Host(url) + ". Check the internet connection and the firewall, then try again.",
            last);
    }

    private static string Host(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : url;

    /// <summary>Connects to the IPv4 address first, then to the others.</summary>
    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
        var ordered = addresses
            .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
            .ToList();

        Exception? last = null;

        foreach (var address in ordered)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex)
            {
                last = ex;
                socket.Dispose();
            }
        }

        throw last ?? new IOException("No address found for " + context.DnsEndPoint.Host);
    }
}
