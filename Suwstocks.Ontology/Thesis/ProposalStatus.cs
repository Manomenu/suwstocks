using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

[JsonConverter(typeof(KebabCaseConverter<ProposalStatus>))]
internal enum ProposalStatus
{
    Waiting,
    Accepted,
    Rejected,
}
