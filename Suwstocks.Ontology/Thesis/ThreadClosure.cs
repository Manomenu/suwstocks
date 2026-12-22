using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<ThreadClosure>))]
public enum ThreadClosure
{
    Resolved,
    Noise,
}
