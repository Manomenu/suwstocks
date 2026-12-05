using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<InitiativeStage>))]
public enum InitiativeStage
{
    OpenOption,
    InProgress,
    SeparateRevenueLine,
    Abandoned,
}
