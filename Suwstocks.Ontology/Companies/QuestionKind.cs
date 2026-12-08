using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<QuestionKind>))]
public enum QuestionKind
{
    Assumption,
    Competitor,
    RevenueEngine,
    CostLine,
    Initiative,
    Legal,
    Announcement,
    PriceMove,
    OutsideThesis,
    Own,
}
