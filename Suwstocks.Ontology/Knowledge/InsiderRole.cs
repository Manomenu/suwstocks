using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<InsiderRole>))]
public enum InsiderRole
{
    Director,
    Officer,
    TenPercentOwner,
    Other,
}
