using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Api;

namespace Suwstocks.Server.Tests.Research;

public sealed class SecClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static readonly Ticker Halvard = Ticker.Parse("HLVD") ?? throw new InvalidOperationException("HLVD is a ticker");

    private TestApp App => server.App;

    private static SecClient Sec(WebApplicationFactory<Program> app) => app.Services.GetRequiredService<SecClient>();

    private static T Answered<T>(ServiceReply<T, SecFailure> reply) =>
        reply.Match(answer => answer, failure => throw new InvalidOperationException($"expected an answer, got {failure}"));

    private static SecFailure? FailureOf<T>(ServiceReply<T, SecFailure> reply) => reply.Match(_ => (SecFailure?)null, failure => failure);

    private static WebApplicationFactory<Program> With(TestApp app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task A_ticker_leads_to_the_company_its_filings_the_text_of_a_filing_and_its_reported_figures()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        var sec = Sec(App);

        var company = Answered(await sec.FindCompanyAsync(Halvard, cancel));
        var filings = Answered(await sec.ListFilingsAsync(company.Cik, cancel));
        var annual = filings.Single(filing => filing.Form == "10-K");
        var document = Answered(await sec.ReadDocumentAsync(annual, cancel));
        var facts = Answered(await sec.ReadFactsAsync(company.Cik, cancel));

        Assert.Equal(new SecCompany(new Cik(9000001), Halvard, "Halvard Instruments Inc."), company);
        Assert.Equal(["8-K", "10-Q", "10-K"], filings.Select(filing => filing.Form));
        Assert.Equal(new DateOnly(2026, 2, 24), annual.FilingDate);
        Assert.Equal(new DateOnly(2025, 12, 31), annual.ReportDate);
        Assert.Contains("FORM 10-K", document, StringComparison.Ordinal);
        Assert.Contains(facts.Facts["us-gaap"]["Revenues"].Units["USD"], fact =>
            fact is { Frame: "CY2025", Value: 412_600_000m, Form: "10-K" }
        );
        Assert.Contains(facts.Facts["dei"]["EntityCommonStockSharesOutstanding"].Units["shares"], fact => fact.Value == 41_612_000m);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task An_unknown_ticker_and_a_company_without_reported_figures_are_failures_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        var sec = Sec(App);
        var quarant = Answered(await sec.FindCompanyAsync(Ticker.Parse("QRNT") ?? throw new InvalidOperationException("a ticker"), cancel));

        var unknown = await sec.FindCompanyAsync(Ticker.Parse("ZZZZ") ?? throw new InvalidOperationException("a ticker"), cancel);
        var noFacts = await sec.ReadFactsAsync(quarant.Cik, cancel);
        var noCompany = await sec.ListFilingsAsync(new Cik(1), cancel);

        Assert.Equal(SecFailure.UnknownTicker, FailureOf(unknown));
        Assert.Equal(SecFailure.NotFound, FailureOf(noFacts));
        Assert.Equal(SecFailure.NotFound, FailureOf(noCompany));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task Without_a_declared_user_agent_nothing_is_sent_and_the_failure_says_it_is_not_configured()
    {
        database.SkipWhenUnavailable();
        await using var undeclared = With(App, new() { ["Sec:UserAgent"] = " " });
        var before = App.Twin.Sec.RequestCount;

        var reply = await Sec(undeclared).FindCompanyAsync(Halvard, TestContext.Current.CancellationToken);

        Assert.Equal(SecFailure.NotConfigured, FailureOf(reply));
        Assert.Equal(before, App.Twin.Sec.RequestCount);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_service_nobody_answers_at_is_unavailable()
    {
        database.SkipWhenUnavailable();
        await using var silent = With(
            App,
            new() { ["Sec:BaseUrl"] = "http://127.0.0.1:9/", ["OpenRouter:BaseUrl"] = "http://127.0.0.1:9/" }
        );

        var sec = await Sec(silent).FindCompanyAsync(Halvard, TestContext.Current.CancellationToken);
        var model = await silent
            .Services.GetRequiredService<OpenRouterClient>()
            .CompleteAsync(
                [ChatMessage.User("Research HLVD.")],
                [],
                null,
                null,
                ModelThinking.Default,
                TestContext.Current.CancellationToken
            );

        Assert.Equal(SecFailure.Unavailable, FailureOf(sec));
        Assert.Equal(ModelFailure.Unavailable, model.Match(_ => (ModelFailure?)null, refusal => refusal.Failure));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    [Trait("criterion", "AC-service-twin-3")]
    public async Task The_same_app_pointed_at_a_throttling_SEC_talks_to_it_and_is_refused()
    {
        database.SkipWhenUnavailable();
        await using var throttling = RunningTwin.Start([]);
        throttling.Sec.Throttle();
        await using var repointed = With(App, TestApp.PointedAt(throttling));
        var before = App.Twin.Sec.RequestCount;

        var reply = await Sec(repointed).FindCompanyAsync(Halvard, TestContext.Current.CancellationToken);

        Assert.Equal(SecFailure.Refused, FailureOf(reply));
        Assert.Equal(1, throttling.Sec.RequestCount);
        Assert.Equal(before, App.Twin.Sec.RequestCount);
    }

    [Fact]
    public async Task Requests_sent_at_once_go_to_the_SEC_one_by_one_an_eighth_of_a_second_apart()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        await using var twin = RunningTwin.Start([]);
        var clock = new FakeTimeProvider();
        await using var paced = With(App, TestApp.PointedAt(twin))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var sec = Sec(paced);

        List<Task<ServiceReply<SecCompany, SecFailure>>> waiting =
        [
            .. Enumerable.Range(0, 3).Select(_ => sec.FindCompanyAsync(Halvard, cancel)),
        ];
        var eighthOfASecond = TimeSpan.FromSeconds(1) / 8;
        List<int> sentBeforeEachAnswer = [];
        List<int> sentJustBeforeTheEighth = [];
        while (waiting.Count > 0)
        {
            var answered = await Task.WhenAny(waiting).WaitAsync(cancel);
            Answered(await answered);
            waiting.Remove(answered);
            sentBeforeEachAnswer.Add(twin.Sec.RequestCount);
            clock.Advance(eighthOfASecond - TimeSpan.FromTicks(1));
            await Task.Delay(TimeSpan.FromMilliseconds(200), cancel);
            sentJustBeforeTheEighth.Add(twin.Sec.RequestCount);
            clock.Advance(TimeSpan.FromTicks(1));
        }

        Assert.Equal([1, 2, 3], sentBeforeEachAnswer);
        Assert.Equal([1, 2, 3], sentJustBeforeTheEighth);
    }
}
