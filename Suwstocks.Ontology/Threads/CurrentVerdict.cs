using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record CurrentVerdict(string Verdict, long? StateChange, string? StateBefore)
{
    internal VerdictKind Kind => KebabCase.Parse<VerdictKind>(Verdict);

    internal AssumptionState? StateToRestore(AssumptionRow assumption) =>
        StateChange is { } change && change == assumption.StateId && StateBefore is { } before
            ? KebabCase.Parse<AssumptionState>(before)
            : null;
}
