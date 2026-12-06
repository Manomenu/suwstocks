using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ReadingThread(
    string Title,
    IReadOnlyList<string> Changes,
    int Earlier,
    bool ReadBefore,
    VerdictKind? Verdict,
    long? Assumption,
    long? Proposal,
    string? Claim,
    AssumptionState? State,
    int Sources
)
{
    internal const int ShownChanges = 3;
}
