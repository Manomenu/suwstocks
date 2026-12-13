using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<BasicsGap>))]
public enum BasicsGap
{
    FilingsUnavailable,
    NoFigures,
    ShortShareHistory,
    BreakpointsPending,
}
