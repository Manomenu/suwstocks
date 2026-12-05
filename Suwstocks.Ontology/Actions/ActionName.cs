using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Actions;

[JsonConverter(typeof(KebabCaseConverter<ActionName>))]
public enum ActionName
{
    StartFollowingCompany,
    StopFollowingCompany,
    RecordObservation,
    RecordEvent,
    MergeEvents,
    SplitEvent,
    ResearchCompany,
    FinishResearch,
}
