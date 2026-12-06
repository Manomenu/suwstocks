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
    string Summary,
    DateTime At,
    string? Verdict,
    int Sources
)
{
    internal ReadingThread ToThread() =>
        new(
            Title,
            Summary,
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
