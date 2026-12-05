using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<ResearchState>))]
public enum ResearchState
{
    Running,
    Finished,
    Failed,
}
