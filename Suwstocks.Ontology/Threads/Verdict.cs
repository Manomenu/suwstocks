using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record Verdict(
    long Id,
    long Event,
    string EventTitle,
    long? Assumption,
    VerdictKind Kind,
    string? Reason,
    Actor By,
    DateTimeOffset At,
    DateTimeOffset? ReplacedAt
);
