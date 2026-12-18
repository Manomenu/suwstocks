using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<ConsensusHorizon>))]
public enum ConsensusHorizon
{
    FiscalYear,
    FiscalQuarter,
}
