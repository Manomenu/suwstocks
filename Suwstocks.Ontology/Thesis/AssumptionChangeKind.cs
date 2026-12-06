using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<AssumptionChangeKind>))]
public enum AssumptionChangeKind
{
    Add,
    Reword,
    Replace,
    Remove,
}
