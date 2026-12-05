using System.Globalization;

namespace Suwstocks.Ontology.Actions;

public sealed record JournalRow(
    long Id,
    DateTime At,
    string Actor,
    string Action,
    string Company,
    string? SubjectKind,
    string? SubjectId,
    string? Reason
)
{
    internal const string Columns = "id, at, actor, action, company, subject_kind AS SubjectKind, subject_id AS SubjectId, reason";

    internal JournalEntry ToEntry() =>
        new(
            Id,
            new DateTimeOffset(At),
            KebabCase.Parse<Actor>(Actor),
            KebabCase.Parse<ActionName>(Action),
            Company,
            SubjectKind is null || SubjectId is null
                ? null
                : new JournalSubject(KebabCase.Parse<JournalSubjectKind>(SubjectKind), long.Parse(SubjectId, CultureInfo.InvariantCulture)),
            Reason
        );
}
