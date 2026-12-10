namespace Suwstocks.Ontology.Basics;

public sealed record CompanyBasics(DateTimeOffset CheckedAt, BasicsFiling? Filing, IReadOnlyList<BasicsAnswer> Answers);
