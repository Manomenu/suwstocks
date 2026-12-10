using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record RecordInsiderTradeInput(
    string Company,
    SourceInput? Source,
    string Accession,
    string Insider,
    InsiderRole Role,
    TradeDirection Direction,
    decimal Shares,
    DateOnly TradedOn,
    decimal? Price = null,
    string? OfficerTitle = null,
    string? Reason = null
) : IActionInput;
