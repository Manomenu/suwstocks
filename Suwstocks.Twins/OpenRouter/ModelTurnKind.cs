using System.Text.Json.Serialization;

namespace Suwstocks.Twins.OpenRouter;

[JsonConverter(typeof(JsonStringEnumConverter<ModelTurnKind>))]
internal enum ModelTurnKind
{
    Says,
    CallsTools,
    Refuses,
    Fails,
    FailsDuringGeneration,
    Pauses,
}
