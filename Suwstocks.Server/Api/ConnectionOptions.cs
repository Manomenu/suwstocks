namespace Suwstocks.Server.Api;

internal sealed class ConnectionOptions
{
    public const string Section = "Connection";

    public Uri? PublicAddress { get; init; }
}
