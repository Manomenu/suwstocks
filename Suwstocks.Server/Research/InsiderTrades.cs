using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal sealed partial class InsiderTrades(
    SecClient sec,
    ActionPipeline pipeline,
    ActionRegistry registry,
    EventStore events,
    ILogger<InsiderTrades> logger
)
{
    private const string Form = "4";
    private const string SourceTitle = "SEC Form 4";

    public async Task<IReadOnlyList<Uri>> CollectAsync(
        SecCompany company,
        DateOnly since,
        DateOnly today,
        CancellationToken cancellationToken
    )
    {
        var listed = await sec.ListFilingsAsync(company.Cik, cancellationToken);
        var known = (await events.EventsAsync(company.Ticker, null, cancellationToken))
            .Where(@event => @event.Kind == EventKind.InsiderTrade)
            .SelectMany(@event => @event.Sources)
            .Select(source => source.Url)
            .ToHashSet();
        List<Uri> recorded = [];
        foreach (var filing in listed.Match(filings => filings, failure => Unlisted(company, failure)))
        {
            if (
                filing.Form != Form
                || filing.FilingDate < since
                || filing.FilingDate > today
                || known.Contains(sec.DocumentAddress(filing))
            )
            {
                continue;
            }
            recorded.AddRange(Enumerable.Repeat(sec.DocumentAddress(filing), await RecordAsync(company, filing, cancellationToken)));
        }
        return recorded;
    }

    private async Task<int> RecordAsync(SecCompany company, SecFiling filing, CancellationToken cancellationToken)
    {
        var read = await sec.ReadOwnershipAsync(filing, cancellationToken);
        if (read.Match(InsiderFiling.Parse, _ => null) is not { } parsed)
        {
            LogUnread(filing.AccessionNumber);
            return 0;
        }
        var action = registry.Actions.OfType<RecordInsiderTrade>().Single();
        var source = new SourceInput(sec.DocumentAddress(filing), SourceKind.Regulator, SourceTitle, filing.FilingDate);
        var recorded = 0;
        foreach (var trade in parsed.Opportunistic())
        {
            var outcome = await pipeline.RunAsync(
                action,
                Actor.Agent,
                new RecordInsiderTradeInput(
                    company.Ticker.Value,
                    source with
                    {
                        Evidence = parsed.ExplanationOf(trade),
                    },
                    filing.AccessionNumber,
                    parsed.Insider,
                    parsed.Role,
                    trade.Direction,
                    trade.Shares,
                    trade.TradedOn,
                    trade.Price,
                    parsed.OfficerTitle
                ),
                cancellationToken
            );
            recorded += outcome.Match(
                _ => 1,
                refusal =>
                {
                    LogRefused(filing.AccessionNumber, refusal);
                    return 0;
                }
            );
        }
        return recorded;
    }

    private IReadOnlyList<SecFiling> Unlisted(SecCompany company, SecFailure failure)
    {
        LogUnlisted(company.Ticker.Value, failure);
        return [];
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The filings of {Company} could not be listed ({Failure}); its insider trades wait for the next research"
    )]
    private partial void LogUnlisted(string company, SecFailure failure);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The insider filing {Accession} could not be read; the next research tries it again"
    )]
    private partial void LogUnread(string accession);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The insider trade of filing {Accession} was refused: {Refusal}")]
    private partial void LogRefused(string accession, ActionRefusal refusal);
}
