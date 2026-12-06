using System.Text.Json;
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
    string Changes,
    DateTime At,
    bool ReadBefore,
    string? Verdict,
    int Sources
)
{
    private const int ShownChanges = 3;

    internal ReadingThread ToThread()
    {
        var changes = JsonSerializer.Deserialize<string[]>(Changes) ?? [];
        return new(
            Title,
            [.. changes.TakeLast(ShownChanges)],
            Math.Max(changes.Length - ShownChanges, 0),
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
}
