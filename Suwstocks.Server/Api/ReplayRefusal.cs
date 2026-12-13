using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Api;

[JsonConverter(typeof(KebabCaseConverter<ReplayRefusal>))]
internal enum ReplayRefusal
{
    Started,
    NotStarted,
    NotInThePast,
    CompaniesExist,
    ResearchRunning,
    NotLater,
    ReachedToday,
}
