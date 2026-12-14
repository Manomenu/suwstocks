namespace Suwstocks.Ontology.Threads;

public sealed record ReadingThread(
    string Title,
    IReadOnlyList<ThreadEntry> Fresh,
    int Earlier,
    ThreadEntry? Opening,
    bool ReadBefore,
    VerdictKind? Verdict,
    ReadingPin Pin
);
