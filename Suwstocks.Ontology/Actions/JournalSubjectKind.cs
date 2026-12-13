using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Actions;

[JsonConverter(typeof(KebabCaseConverter<JournalSubjectKind>))]
public enum JournalSubjectKind
{
    Observation,
    Event,
    Promise,
    ThesisChange,
    AssumptionState,
    ResearchRun,
    Verdict,
    Thread,
    ThreadEntry,
    BasicsCheck,
}
