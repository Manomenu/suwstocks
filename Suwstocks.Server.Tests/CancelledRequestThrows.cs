namespace Suwstocks.Server.Tests;

internal sealed class CancelledRequestThrows : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            response.Dispose();
            throw new OperationCanceledException(
                "The test server answers a request its client gave up on, where a real connection answers nothing: the client sees the cancellation, as it would on the network.",
                cancellationToken
            );
        }
        return response;
    }
}
