using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Api;

[JsonConverter(typeof(KebabCaseConverter<Installation>))]
internal enum Installation
{
    SelfHosted,
    Deployed,
}
