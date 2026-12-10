namespace Suwstocks.Ontology.Basics;

public sealed record BasicsCheckRow(
    long Id,
    string Company,
    DateTime CheckedAt,
    string? Filing,
    string? Form,
    DateOnly? FiledOn,
    DateOnly? BreakpointsOn
)
{
    internal BasicsFiling? ToFiling() =>
        Filing is { } accession && ReportForms.Of(Form) is { } form && FiledOn is { } filed ? new(accession, form, filed) : null;
}
