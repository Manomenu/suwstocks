using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<EvidenceKind>))]
public enum EvidenceKind
{
    Quote,
    Explanation,
}
