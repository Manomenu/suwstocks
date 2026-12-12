using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<ModelThinking>))]
public enum ModelThinking
{
    Default,
    Medium,
    High,
}
