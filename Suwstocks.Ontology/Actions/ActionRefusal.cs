using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Actions;

[JsonConverter(typeof(KebabCaseConverter<ActionRefusal>))]
public enum ActionRefusal
{
    ActorNotAllowed,
    TickerInvalid,
    CompanyNameMissing,
    CompanyUnknown,
    CompanyAlreadyFollowed,
    CompanyNotFollowed,
    SourceMissing,
    SourceInvalid,
    SubjectInvalid,
    IndicatorMissing,
    PeriodInvalid,
    ValueInvalid,
    EventIncomplete,
    EventUnknown,
    MergeInvalid,
    SplitInvalid,
    CompanyAlreadyKnown,
    ThesisMissing,
    ThesisAccepted,
    ThesisIncomplete,
    ChangeEmpty,
    AssumptionIncomplete,
    WatchInvalid,
    AssumptionUnknown,
    BasisMissing,
    BasisUnknown,
    ProposalUnknown,
    StateMissing,
    StateUnchanged,
    ReasonMissing,
    ResearchRunning,
    ResearchNotRunning,
}
