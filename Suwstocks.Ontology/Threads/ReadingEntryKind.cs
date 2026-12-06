using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

[JsonConverter(typeof(KebabCaseConverter<ReadingEntryKind>))]
public enum ReadingEntryKind
{
    Thread,
    Proposal,
    Research,
}
