using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<AssumptionState>))]
public enum AssumptionState
{
    Holds,
    Strengthened,
    UnderPressure,
    Broken,
}
