using Suwstocks.Twins.Api;

namespace Suwstocks.Twins;

internal static class TwinEntry
{
    private static Task Main(string[] args) => RunningTwin.RunUntilStoppedAsync(args);
}
