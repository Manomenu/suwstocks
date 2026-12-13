using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;

namespace Suwstocks.Server.Tests.Basics;

public sealed class BasicsPreviousTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static BasicsFiling Report(string accession, int day) =>
        new(accession, ReportForm.QuarterlyReport, new DateOnly(2026, 11, day));

    private async Task RecordAsync(string ticker, BasicsFiling filing, BasicsAnswerInput answer)
    {
        var action = server.App.Services.GetRequiredService<ActionRegistry>().Actions.OfType<RecordBasics>().Single();
        var outcome = await server
            .App.Services.GetRequiredService<ActionPipeline>()
            .RunAsync(action, Actor.BasicsCheck, new RecordBasicsInput(ticker, filing, [answer]), Cancellation);
        Assert.Null(outcome.Match<ActionRefusal?>(_ => null, reason => reason));
    }

    [Fact]
    public async Task A_check_the_sec_interrupted_is_no_previous_report_so_the_next_report_shows_no_earlier_answer()
    {
        database.SkipWhenUnavailable();
        using var client = server.App.CreateClient();
        var ticker = Calls.FreshTicker();
        (await Calls.RunAsync(client, "add-company", new { ticker })).EnsureSuccessStatusCode();

        await RecordAsync(
            ticker,
            Report("0000000001-26-000001", 2),
            BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, BasicsGap.FilingsUnavailable)
        );
        await RecordAsync(
            ticker,
            Report("0000000001-26-000002", 9),
            new BasicsAnswerInput(
                BasicsRule.ShareIssuance,
                BasicsVerdict.NoFlag,
                Measured: 1m,
                Compared: 20m,
                Position: 40,
                From: "2020-12-31",
                To: "2025-12-31"
            )
        );

        var shown = await client.GetFromJsonAsync<CompanyBasics>($"/api/companies/{ticker}/basics", Cancellation);
        Assert.Null(Assert.Single(shown?.Answers ?? []).Previous);
    }
}
