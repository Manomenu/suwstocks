using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record CurrentVerdict(string Verdict)
{
    internal VerdictKind Kind => KebabCase.Parse<VerdictKind>(Verdict);
}
