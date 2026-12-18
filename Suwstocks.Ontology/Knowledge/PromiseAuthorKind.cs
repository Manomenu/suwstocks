using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<PromiseAuthorKind>))]
public enum PromiseAuthorKind
{
    Company,
    Regulator,
    Customer,
    Bank,
    Analysts,
    Other,
}
