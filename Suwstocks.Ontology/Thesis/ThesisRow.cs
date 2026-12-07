using System.Diagnostics;

namespace Suwstocks.Ontology.Thesis;

internal sealed record ThesisRow(string? Sentence, string? MarketBlind, string? NoThesis)
{
    public ThesisStatus Status =>
        (Sentence, NoThesis) switch
        {
            ({ } sentence, _) => new AcceptedThesis(sentence, MarketBlind),
            (null, { } reason) => new NoThesisSeen(reason),
            _ => throw new UnreachableException("A thesis row holds neither a sentence nor a reason."),
        };
}
