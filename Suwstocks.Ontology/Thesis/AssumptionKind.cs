using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<AssumptionKind>))]
public enum AssumptionKind
{
    MustHappen,
    MustStayTrue,
    MustNotHappen,
    MayHappen,
}
