using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

[JsonConverter(typeof(KebabCaseConverter<TriggerOutcome>))]
public enum TriggerOutcome
{
    None,
    Waiting,
    Accepted,
    Rejected,
}
