using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal sealed partial class BasicsChecker(
    SecClient sec,
    IssuanceBreakpointsSource breakpoints,
    ActionPipeline pipeline,
    ActionRegistry registry,
    ILogger<BasicsChecker> logger
)
{
    private static BasicsFiling? LatestReport(IEnumerable<SecFiling> filings) =>
        filings
            .OrderByDescending(filing => filing.FilingDate)
            .Select(filing =>
                ReportForms.Of(filing.Form) is { } form ? new BasicsFiling(filing.AccessionNumber, form, filing.FilingDate) : null
            )
            .FirstOrDefault(filing => filing is not null);

    public async Task<IReadOnlyList<SecTickerRow>> ListedAsync(CancellationToken cancellationToken) =>
        (await sec.ListCompaniesAsync(cancellationToken)).Match(rows => rows, _ => []);

    public async Task<BasicsFiling?> LatestReportAsync(
        Ticker ticker,
        IReadOnlyList<SecTickerRow> listed,
        CancellationToken cancellationToken
    ) =>
        listed.FirstOrDefault(row => ticker.IsListedAs(row.Ticker)) is { } row
            ? (await sec.ListFilingsAsync(new Cik(row.Cik), cancellationToken)).Match(LatestReport, _ => null)
            : null;

    public async Task CheckAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var found = await FiguresAsync(ticker, cancellationToken);
        var (facts, gap) = (found.Facts, found.Gap);
        var issuance = breakpoints.Current;
        BasicsAnswerInput[] answers =
        [
            facts is null ? BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, gap) : BasicsAnswers.Issuance(facts, issuance),
        ];
        var outcome = await pipeline.RunAsync(
            registry.Actions.OfType<RecordBasics>().Single(),
            Actor.BasicsCheck,
            new RecordBasicsInput(ticker.Value, found.Filing, answers, issuance),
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The basics check of {Ticker} was refused: {Refusal}")]
    private partial void LogRefused(string ticker, string refusal);
}
