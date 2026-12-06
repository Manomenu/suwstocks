using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<QuestionKind>))]
public enum QuestionKind
{
    Assumption,
    Competitor,
    RevenueEngine,
    Initiative,
    Legal,
    Announcement,
    PriceMove,
    OutsideThesis,
    Own,
}
