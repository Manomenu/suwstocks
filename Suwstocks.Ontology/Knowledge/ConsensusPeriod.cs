namespace Suwstocks.Ontology.Knowledge;

public sealed record ConsensusPeriod(
    string Period,
    DateOnly Ends,
    ConsensusHorizon Horizon,
    decimal? RevenueAverage,
    decimal? RevenueLow,
    decimal? RevenueHigh,
    int? RevenueAnalysts,
    decimal? EpsAverage,
    decimal? EpsLow,
    decimal? EpsHigh,
    int? EpsAnalysts,
    decimal? EpsAverage7DaysAgo,
    decimal? EpsAverage30DaysAgo,
    decimal? EpsAverage60DaysAgo,
    decimal? EpsAverage90DaysAgo,
    int? EpsUpLast7Days,
    int? EpsDownLast7Days,
    int? EpsUpLast30Days,
    int? EpsDownLast30Days
);
