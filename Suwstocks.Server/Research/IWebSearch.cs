namespace Suwstocks.Server.Research;

internal interface IWebSearch
{
    Task<ServiceReply<WebSearchFound, SearchFailure>> SearchAsync(string query, DateOnly? asOf, CancellationToken cancellationToken);
}
