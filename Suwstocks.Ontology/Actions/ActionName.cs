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
    AddCompany,
    ProposeThesisChange,
    AcceptProposal,
    RejectProposal,
    ChangeThesis,
    ChangeAssumptionState,
    ReportNoThesis,
    ResearchCompany,
    FinishResearch,
    AssignVerdict,
    OpenThread,
    ExtendThread,
    CloseThread,
    ReopenThread,
    MarkAsRead,
    MarkAsUnread,
    SetDailyBudget,
    RecordBasics,
    KeepTranscript,
}
