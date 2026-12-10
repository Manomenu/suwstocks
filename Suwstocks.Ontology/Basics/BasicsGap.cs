using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<BasicsGap>))]
public enum BasicsGap
{
    FilingsUnavailable,
    NoFigures,
    ShortRevenueHistory,
    NoShares,
    PriceUnavailable,
    LineUnavailable,
    ForecastsUnavailable,
    NoForecasts,
    NoEarlierForecast,
    ShortShareHistory,
    BreakpointsPending,
}
