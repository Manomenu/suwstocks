using System.Text.Json;

namespace Suwstocks.Server.Research;

internal static class SearchFailures
{
    public static SearchFailure FromStatus(int status) =>
        status switch
        {
            StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => SearchFailure.NotConfigured,
            StatusCodes.Status402PaymentRequired => SearchFailure.OutOfCredits,
            _ => SearchFailure.Unavailable,
        };

    public static bool IsNoAnswer(Exception error, CancellationToken cancellationToken) =>
        error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested;
}
