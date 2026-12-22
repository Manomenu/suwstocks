using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<ObservationStatus>))]
public enum ObservationStatus
{
    Current,
    Superseded,
    Disputed,
}
