using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<EventKind>))]
public enum EventKind
{
    Results,
    Announcement,
    ManagementChange,
    Acquisition,
    Contract,
    Product,
    Legal,
    Regulatory,
    Competition,
    Capital,
    PriceMove,
    InsiderTrade,
    Other,
}
