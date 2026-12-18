using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record SourceRow(
    long Backs,
    long Id,
    string Location,
    string Kind,
    string Title,
    DateOnly PublishedOn,
    string? Company,
    string? Quarter,
    int? Number,
    string? Speaker,
    string? Role,
    string? Words,
    string? ProofKind,
    string? ProofWords,
    string? ConsensusCompany,
    DateOnly? ConsensusReadOn
)
{
    internal static string Columns(string link) => $"""
        src.id, src.url AS Location, src.kind, src.title, src.published_on AS PublishedOn,
        tr.company, tr.quarter, st.number, st.speaker, st.role, st.words, {link}.evidence_kind AS ProofKind, {link}.evidence AS ProofWords,
        cc.company AS ConsensusCompany, cc.read_on AS ConsensusReadOn
        """;

    internal const string Sources = """
        (sources src
        LEFT JOIN transcript_statements st ON st.id = src.statement
        LEFT JOIN transcripts tr ON tr.id = st.transcript
        LEFT JOIN consensus_copies cc ON cc.id = src.consensus)
        """;

    internal Source ToSource() =>
        new(
            Id,
            new Uri(Location),
            KebabCase.Parse<SourceKind>(Kind),
            Title,
            PublishedOn,
            Number is { } number ? new Statement(Company ?? "", Quarter ?? "", number, Speaker ?? "", Role ?? "", Words ?? "") : null,
            ProofKind is { } kind && ProofWords is { } words ? new Evidence(KebabCase.Parse<EvidenceKind>(kind), words) : null,
            ConsensusCompany is { } company && ConsensusReadOn is { } readOn ? new ConsensusCopy(company, readOn) : null
        );
}
