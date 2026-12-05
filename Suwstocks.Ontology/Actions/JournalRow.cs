namespace Suwstocks.Ontology.Actions;

public sealed record JournalRow(long Id, DateTime At, string Actor, string Action, string Company, string? Change, string? Reason)
{
    internal const string Columns = "id, at, actor, action, company, change, reason";

    internal JournalEntry ToEntry() =>
        new(Id, new DateTimeOffset(At), KebabCase.Parse<Actor>(Actor), KebabCase.Parse<ActionName>(Action), Company, Change, Reason);
}
