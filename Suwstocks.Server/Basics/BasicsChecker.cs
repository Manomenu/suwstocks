using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal sealed partial class BasicsChecker(
    SecClient sec,
    TiingoClient prices,
    FrenchClient french,
    AlphaVantageClient analysts,
    IssuanceBreakpointsSource breakpoints,
    BasicsStore store,
    ActionPipeline pipeline,
    ActionRegistry registry,
    TimeProvider clock,
    ILogger<BasicsChecker> logger
)
{
    public const int ForecastLookBackDays = 90;

    private const int PriceDays = 10;

    private static readonly string[] Reports = ["10-K", "10-Q"];

    public static BasicsFiling? LatestReport(IEnumerable<SecFiling> filings) =>
        filings
            .Where(filing => Reports.Contains(filing.Form))
            .OrderByDescending(filing => filing.FilingDate)
            .Select(filing => new BasicsFiling(filing.AccessionNumber, filing.Form, filing.FilingDate))
            .FirstOrDefault();

    public async Task<BasicsFiling?> LatestReportAsync(Ticker ticker, CancellationToken cancellationToken) =>
        await (await sec.FindCompanyAsync(ticker, cancellationToken)).Match(
            async company => (await sec.ListFilingsAsync(company.Cik, cancellationToken)).Match(LatestReport, _ => null),
            _ => Task.FromResult<BasicsFiling?>(null)
        );

    public async Task CheckAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var found = await FiguresAsync(ticker, cancellationToken);
        var (facts, gap) = (found.Facts, found.Gap);
        var (forecastAnswer, forecasts) = await ForecastsAsync(ticker, today, cancellationToken);
        var issuance = breakpoints.Current;
        BasicsAnswerInput[] answers =
        [
            facts is null
                ? BasicsAnswerInput.Missing(BasicsRule.NotMicrocap, gap)
                : await MicrocapAsync(ticker, facts, today, cancellationToken),
            facts is null ? BasicsAnswerInput.Missing(BasicsRule.RevenueGrowing, gap) : BasicsAnswers.Revenue(facts),
            forecastAnswer,
            facts is null ? BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, gap) : BasicsAnswers.Issuance(facts, issuance),
        ];
        var outcome = await pipeline.RunAsync(
            registry.Actions.OfType<RecordBasics>().Single(),
            Actor.BasicsCheck,
            new RecordBasicsInput(ticker.Value, found.Filing, answers, forecasts, issuance),
            cancellationToken
        );
        if (outcome.Match(_ => (ActionRefusal?)null, refused => refused) is { } refusal)
        {
            LogRefused(ticker.Value, refusal.ToString());
        }
    }

    private async Task<SecFigures> FiguresAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var found = await sec.FindCompanyAsync(ticker, cancellationToken);
        if (found.Match<SecCompany?>(company => company, _ => null) is not { } company)
        {
            return new SecFigures(
                null,
                null,
                found.Match(
                    _ => BasicsGap.NoFigures,
                    failure => failure is SecFailure.UnknownTicker ? BasicsGap.NoFigures : BasicsGap.FilingsUnavailable
                )
            );
        }
        var filing = (await sec.ListFilingsAsync(company.Cik, cancellationToken)).Match(LatestReport, _ => null);
        return (await sec.ReadFactsAsync(company.Cik, cancellationToken)).Match(
            facts => new SecFigures(filing, facts, BasicsGap.NoFigures),
            failure => new SecFigures(filing, null, failure is SecFailure.NotFound ? BasicsGap.NoFigures : BasicsGap.FilingsUnavailable)
        );
    }

    private async Task<BasicsAnswerInput> MicrocapAsync(
        Ticker ticker,
        SecCompanyFacts facts,
        DateOnly today,
        CancellationToken cancellationToken
    )
    {
        if (CompanyFigures.SharesOutstanding(facts) is not { } shares)
        {
            return BasicsAnswerInput.Missing(BasicsRule.NotMicrocap, BasicsGap.NoShares);
        }
        var close = (await prices.DailyAsync(ticker.Value, today.AddDays(-PriceDays), today, cancellationToken)).Match(
            closes => closes.Count > 0 ? closes[^1] : null,
            _ => null
        );
        if (close is null)
        {
            return BasicsAnswerInput.Missing(BasicsRule.NotMicrocap, BasicsGap.PriceUnavailable);
        }
        return await french.MicrocapLineAsync(cancellationToken) is { } line
            ? BasicsAnswers.Microcap(shares, close, line)
            : BasicsAnswerInput.Missing(BasicsRule.NotMicrocap, BasicsGap.LineUnavailable);
    }

    private async Task<(BasicsAnswerInput Answer, IReadOnlyList<ForecastInput> Read)> ForecastsAsync(
        Ticker ticker,
        DateOnly today,
        CancellationToken cancellationToken
    )
    {
        var reply = await analysts.FiscalYearsAsync(ticker.Value, cancellationToken);
        var estimates = reply.Match<IReadOnlyList<EarningsEstimate>?>(found => found, _ => null);
        if (estimates is null)
        {
            return (BasicsAnswerInput.Missing(BasicsRule.ForecastsRaised, BasicsGap.ForecastsUnavailable), []);
        }
        var read = BasicsAnswers.Read(estimates, today, today.AddDays(-ForecastLookBackDays));
        var known = await store.ForecastsAsync(ticker, cancellationToken);
        return (BasicsAnswers.Forecasts(estimates, [.. known, .. read], today), read);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The basics check of {Ticker} was refused: {Refusal}")]
    private partial void LogRefused(string ticker, string refusal);
}
