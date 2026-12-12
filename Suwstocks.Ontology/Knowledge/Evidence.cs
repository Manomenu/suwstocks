using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record Evidence(EvidenceKind Kind, string Words)
{
    internal string KindColumn => KebabCase.Of(Kind);

    internal string WordsColumn => Words.Trim();
}
