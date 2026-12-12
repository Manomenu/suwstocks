using Suwstocks.Twins.AlphaVantage;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public sealed class TwinAlphaVantageTarget : IAsyncDisposable
{
    private const string Ticker = "HLVD";

    private readonly RunningTwin twin = RunningTwin.Start([]);

    public TwinAlphaVantageTarget()
    {
        twin.AlphaVantage.Seed(
            new TwinEstimates(
                Ticker,
                [new("2026-12-31", "fiscal year", "2.1000", "2.0000", "12"), new("2027-12-31", "fiscal year", "2.5500", "2.4000", "12")]
            )
        );
    }

    internal AlphaVantageTarget Target => new(twin.AlphaVantageBaseAddress, "conformance-key", Ticker, "2026Q3");

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
