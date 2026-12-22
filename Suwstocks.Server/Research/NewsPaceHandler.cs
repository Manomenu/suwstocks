namespace Suwstocks.Server.Research;

internal sealed class NewsPaceHandler(NewsPace pace) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await pace.WaitAsync(cancellationToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
