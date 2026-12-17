using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ThesisHistoryRow(
    long Id,
    DateTime At,
    string Actor,
    string Action,
    string Company,
    string? SubjectKind,
    string? SubjectId,
    string? Reason,
    string? Edit,
    long? StateOf,
    string? State,
    string? StateClaim,
    long? StateEvent,
    string? EventTitle
)
{
    internal ThesisHistoryEntry ToEntry()
    {
        var edit = Edit is null ? null : ThesisStore.EditOf(Edit);
        var state =
            StateOf is { } assumption && State is not null
                ? new StateChange(assumption, StateClaim ?? "", KebabCase.Parse<AssumptionState>(State), StateEvent, EventTitle)
                : null;
        IEnumerable<long?> concerns = edit is null
            ? [state?.Assumption]
            : [.. edit.Assumptions.SelectMany(one => new[] { one.Assumption, one.Replaced }), edit.State?.Assumption];
        return new ThesisHistoryEntry(
            new JournalRow(Id, At, Actor, Action, Company, SubjectKind, SubjectId, Reason).ToEntry(),
            edit,
            state,
            [.. concerns.OfType<long>().Distinct()]
        );
    }
}
