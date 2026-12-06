using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record UnreadThreadRow(
    long Id,
    string Company,
    string CompanyName,
    string Title,
    long? Assumption,
    long? Proposal,
    string? Claim,
    string? State,
    DateTime At,
    bool ReadBefore,
    string? Verdict,
    int Sources
)
{
    internal ReadingThread ToThread(IReadOnlyList<string> changes) =>
        new(
            Title,
            [.. changes.TakeLast(ReadingThread.ShownChanges)],
            Math.Max(changes.Count - ReadingThread.ShownChanges, 0),
            ReadBefore,
            Verdict is null ? null : KebabCase.Parse<VerdictKind>(Verdict),
            Assumption,
            Proposal,
            Claim,
            Assumption is null ? null
                : State is null ? AssumptionState.Holds
                : KebabCase.Parse<AssumptionState>(State),
            Sources
        );
}
