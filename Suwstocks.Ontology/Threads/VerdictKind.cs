using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

[JsonConverter(typeof(KebabCaseConverter<VerdictKind>))]
public enum VerdictKind
{
    Supports,
    Pressures,
    Breaks,
    OutsideThesis,
    Noise,
}
