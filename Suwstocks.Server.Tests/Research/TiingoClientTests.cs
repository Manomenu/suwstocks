using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Server.Tests.Research;

public sealed class TiingoClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static readonly DateOnly From = new(2025, 10, 1);
    private static readonly DateOnly To = new(2025, 10, 31);

    private TestApp App => server.App;

    private static TiingoClient Tiingo(WebApplicationFactory<Program> app) => app.Services.GetRequiredService<TiingoClient>();

    private static PriceFailure? FailureOf<T>(ServiceReply<T, PriceFailure> reply) =>
        reply.Match(_ => (PriceFailure?)null, failure => failure);

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task A_ticker_leads_to_its_adjusted_daily_closes_in_order_of_days()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        App.Twin.Tiingo.Seed(new TwinPrices("MRRW", [new(new DateOnly(2025, 10, 3), 101.5m), new(new DateOnly(2025, 10, 2), 100m)]));

        var closes = (await Tiingo(App).DailyAsync("MRRW", From, To, cancel)).Match(
            answer => answer,
            failure => throw new InvalidOperationException($"expected closes, got {failure}")
        );
        App.Twin.Tiingo.Forget();

        Assert.Equal([new(new DateOnly(2025, 10, 2), 100m), new DailyClose(new DateOnly(2025, 10, 3), 101.5m)], closes);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task Without_a_key_nothing_is_sent_and_an_unknown_ticker_is_a_failure_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        await using var noKey = App.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(
                (_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Tiingo:ApiKey"] = "" })
            )
        );

        var withoutKey = await Tiingo(noKey).DailyAsync("MRRW", From, To, cancel);
        var unknown = await Tiingo(App).DailyAsync("NOSUCH", From, To, cancel);

        Assert.Equal(PriceFailure.NotConfigured, FailureOf(withoutKey));
        Assert.Equal(PriceFailure.UnknownTicker, FailureOf(unknown));
    }
}
