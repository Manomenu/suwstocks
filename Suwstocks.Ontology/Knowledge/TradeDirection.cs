using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<TradeDirection>))]
public enum TradeDirection
{
    Buy,
    Sell,
}
