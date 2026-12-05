namespace Suwstocks.Server.Api;

internal sealed class ConnectionOptions
{
    public const string Section = "Connection";
    public const string Invalid =
        "Connection:PublicAddress must be empty or an absolute http or https address without user info: scheme, host and optional port, nothing else.";

    public Uri? PublicAddress { get; init; }

    public static bool IsValid(ConnectionOptions options) =>
        options.PublicAddress is null
        || (
            options.PublicAddress.IsAbsoluteUri
            && options.PublicAddress.Scheme is "http" or "https"
            && options.PublicAddress.UserInfo.Length == 0
        );
}
