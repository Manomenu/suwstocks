using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Actions;

[JsonConverter(typeof(KebabCaseConverter<Actor>))]
public enum Actor
{
    Owner,
    Agent,
    Claude,
    OwnerViaClaude,
    OwnerViaAgent,
    MorningRun,
    OwnerInDebug,
    BasicsCheck,
    ThresholdCheck,
}
