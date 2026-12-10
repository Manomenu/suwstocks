using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<StyleFit>))]
public enum StyleFit
{
    Fits,
    DoesNotFit,
    Unknown,
}
