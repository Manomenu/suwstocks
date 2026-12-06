using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<SourceKind>))]
public enum SourceKind
{
    Filing,
    Announcement,
    Transcript,
    Regulator,
    Court,
    Press,
    Prices,
    Other,
}
