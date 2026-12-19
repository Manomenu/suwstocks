using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<ThresholdSide>))]
public enum ThresholdSide
{
    Below,
    Above,
}
