namespace Suwstocks.Ontology.Threads;

public sealed record CompanyThreads(IReadOnlyList<CompanyThread> Threads, IReadOnlyList<Verdict> Verdicts, IReadOnlyList<Trigger> Triggers);
