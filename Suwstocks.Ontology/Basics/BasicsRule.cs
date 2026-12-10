using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<BasicsRule>))]
public enum BasicsRule
{
    NotMicrocap,
    RevenueGrowing,
    ForecastsRaised,
    ShareIssuance,
}
