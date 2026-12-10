using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<ValueKind>))]
public enum ValueKind
{
    Text,
    Money,
    Percent,
    Count,
    Year,
    Flag,
    Stage,
    Number,
}
