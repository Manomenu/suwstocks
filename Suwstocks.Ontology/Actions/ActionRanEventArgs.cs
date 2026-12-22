namespace Suwstocks.Ontology.Actions;

public sealed class ActionRanEventArgs(JournalEntry entry) : EventArgs
{
    public JournalEntry Entry { get; } = entry;
}
