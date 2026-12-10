using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<BasicsVerdict>))]
public enum BasicsVerdict
{
    Fits,
    DoesNotFit,
    Flag,
    NoFlag,
    NoData,
}
