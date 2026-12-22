namespace Suwstocks.Ontology.Threads;

public sealed record ReadingThread(
    string Title,
    IReadOnlyList<string> Changes,
    int Earlier,
    bool ReadBefore,
    VerdictKind? Verdict,
    ReadingPin Pin,
    int Sources
);
