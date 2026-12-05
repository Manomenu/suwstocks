using System.Net;

namespace Suwstocks.Server.Tests;

internal sealed class LoopbackOnlyHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = request.RequestUri?.Host.Trim('[', ']') ?? "";
        if (host != "localhost" && !(IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address)))
        {
            throw new InvalidOperationException(
                $"A test called {request.RequestUri}: tests never leave the machine, so point OpenRouter:BaseUrl, Sec:BaseUrl and Sec:DataUrl at the twin (Suwstocks.Twins, started by TestApp) instead of a real host."
            );
        }
        return base.SendAsync(request, cancellationToken);
    }
}
