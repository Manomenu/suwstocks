namespace Suwstocks.Ontology.Thesis;

public sealed record WaitingRow(long Id, DateTime ProposedAt, string Edit, string? Reason = null)
{
    internal static readonly string ProposedReason = $"""
        LEFT JOIN LATERAL (
            SELECT pj.reason FROM journal pj
            WHERE pj.subject_kind = '{Actions.KebabCase.Of(Actions.JournalSubjectKind.ThesisChange)}' AND pj.subject_id = tc.id::text
                AND pj.action = '{Actions.KebabCase.Of(Actions.ActionName.ProposeThesisChange)}'
            ORDER BY pj.id DESC LIMIT 1
        ) proposed ON true
        """;
}
