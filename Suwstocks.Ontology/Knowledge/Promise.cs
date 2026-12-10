namespace Suwstocks.Ontology.Knowledge;

public sealed record Promise(
    long Id,
    PromiseAuthor Author,
    string Words,
    DateOnly SaidOn,
    DateOnly? Deadline,
    PromiseTarget Target,
    PromiseState State,
    IReadOnlyList<Source> Sources
);
