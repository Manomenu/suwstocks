namespace Suwstocks.Server.Research;

internal sealed partial class WebDocuments(HttpClient http, ILogger<WebDocuments> logger)
{
    public async Task<FetchedDocument?> FetchAsync(Uri address, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(address, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogDocumentStatus((int)response.StatusCode, address.Host);
                return null;
            }
            return new FetchedDocument(
                response.Content.Headers.ContentType?.MediaType ?? "",
                await response.Content.ReadAsByteArrayAsync(cancellationToken)
            );
        }
        catch (Exception error)
            when (error is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogDocumentUnanswered(error.GetType().Name, address.Host);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Host} answered a document read with HTTP {Status}")]
    private partial void LogDocumentStatus(int status, string host);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Host} did not answer a document read: {Kind}")]
    private partial void LogDocumentUnanswered(string kind, string host);
}
