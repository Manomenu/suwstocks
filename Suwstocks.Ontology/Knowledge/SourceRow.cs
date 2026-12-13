using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record SourceRow(
    long Backs,
    long Id,
    string Location,
    string Kind,
    string Title,
    DateOnly PublishedOn,
    string? Quarter,
    int? Number,
    string? Speaker,
    string? Role,
    string? Words,
    string? ProofKind,
    string? ProofWords
)
{
    internal static string Columns(string? evidenceOf) =>
        evidenceOf is null ? ColumnsOf("NULL", "NULL") : ColumnsOf($"{evidenceOf}.evidence_kind", $"{evidenceOf}.evidence");

    private static string ColumnsOf(string proofKind, string proofWords) => $"""
        src.id, src.url AS Location, src.kind, src.title, src.published_on AS PublishedOn,
        tr.quarter, st.number, st.speaker, st.role, st.words, {proofKind} AS ProofKind, {proofWords} AS ProofWords
        """;

    internal const string Sources = """
        (sources src
        LEFT JOIN transcript_statements st ON st.id = src.statement
        LEFT JOIN transcripts tr ON tr.id = st.transcript)
        """;

    internal Source ToSource() =>
        new(
            Id,
            new Uri(Location),
            KebabCase.Parse<SourceKind>(Kind),
            Title,
            PublishedOn,
            Number is { } number ? new Statement(Quarter ?? "", number, Speaker ?? "", Role ?? "", Words ?? "") : null,
            ProofKind is { } kind && ProofWords is { } words ? new Evidence(KebabCase.Parse<EvidenceKind>(kind), words) : null
        );
}
