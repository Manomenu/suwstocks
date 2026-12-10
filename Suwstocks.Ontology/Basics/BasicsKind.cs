using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<BasicsKind>))]
public enum BasicsKind
{
    Style,
    Flag,
}
