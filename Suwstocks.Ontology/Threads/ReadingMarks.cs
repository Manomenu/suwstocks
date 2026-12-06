using System.Diagnostics;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

internal static class ReadingMarks
{
    public static async Task<ActionOutcome<ActionEffect>> SetAsync(
        ReadingEntryInput input,
        ActionScope scope,
        bool read,
        CancellationToken cancellationToken
    )
    {
        if (input.Kind is not { } kind || await ThreadStore.MarkTargetAsync(scope, kind, input.Id, cancellationToken) is not { } target)
        {
            return ActionOutcome<ActionEffect>.Of(ActionRefusal.EntryUnknown);
        }
        await ThreadStore.MarkAsync(scope, kind, input.Id, read ? target.UpTo : null, cancellationToken);
        if (target.Proposal is { } proposal)
        {
            await ThreadStore.MarkAsync(scope, ReadingEntryKind.Proposal, proposal, read ? proposal : null, cancellationToken);
        }
        var subject = kind switch
        {
            ReadingEntryKind.Thread => JournalSubjectKind.Thread,
            ReadingEntryKind.Proposal => JournalSubjectKind.ThesisChange,
            ReadingEntryKind.Research => JournalSubjectKind.ResearchRun,
            _ => throw new UnreachableException($"The reading entry kind {kind} has no journal subject."),
        };
        return ActionOutcome<ActionEffect>.Of(new ActionEffect(target.Company, new JournalSubject(subject, input.Id)));
    }
}
