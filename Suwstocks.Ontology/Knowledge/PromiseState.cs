using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<PromiseState>))]
public enum PromiseState
{
    Pending,
    Delivered,
    Above,
    Below,
    NotDelivered,
    Overdue,
}
