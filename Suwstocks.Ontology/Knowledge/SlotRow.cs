namespace Suwstocks.Ontology.Knowledge;

public sealed record SlotRow(
    long Id,
    string Indicator,
    string? Subject,
    string? Competitor,
    string? CompetitorName,
    bool? CompetitorFollowed,
    string? Period
);
