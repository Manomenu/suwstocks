using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.WorkLog;

[JsonConverter(typeof(KebabCaseConverter<WorkStep>))]
internal enum WorkStep
{
    Tool,
    Model,
    RunEnd,
}
