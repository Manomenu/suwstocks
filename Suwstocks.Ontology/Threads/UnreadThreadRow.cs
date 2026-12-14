using System.Diagnostics;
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
    string Fresh,
    DateTime At,
    bool ReadBefore,
    string? Verdict
)
{
    private ReadingPin Pin =>
        (Assumption, Proposal, Claim) switch
        {
            ({ } assumption, null, { } claim) => new ReadingAssumptionPin(
                assumption,
                claim,
                State is null ? AssumptionState.Holds : KebabCase.Parse<AssumptionState>(State)
            ),
            (null, { } proposal, null) => new ReadingProposalPin(proposal),
            _ => throw new UnreachableException($"The thread {Id} is pinned to not exactly one of an assumption and a proposal."),
        };

    internal ReadingThread ToThread(IReadOnlyList<ThreadEntry> timeline)
    {
        var fresh = (JsonSerializer.Deserialize<long[]>(Fresh) ?? []).ToHashSet();
        var earlier = timeline.Where(entry => !fresh.Contains(entry.Id)).ToList();
        return new(
            Title,
            [.. timeline.Where(entry => fresh.Contains(entry.Id))],
            earlier.Count,
            earlier.LastOrDefault(),
            ReadBefore,
            Verdict is null ? null : KebabCase.Parse<VerdictKind>(Verdict),
            Pin
        );
    }
}
