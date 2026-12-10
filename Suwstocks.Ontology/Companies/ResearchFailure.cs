using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<ResearchFailure>))]
public enum ResearchFailure
{
    ModelNotConfigured,
    ModelOutOfCredits,
    ModelRateLimited,
    ModelRejected,
    ModelUnavailable,
    ModelRefused,
    ModelPriceUnknown,
    SecNotConfigured,
    SecUnknownCompany,
    SecRefused,
    SecUnavailable,
    PricesNotConfigured,
    PricesUnknownCompany,
    PricesRateLimited,
    PricesUnavailable,
    NewsNotConfigured,
    NewsRateLimited,
    NewsUnavailable,
    MoveNotJudged,
    QuestionSkipped,
    FactSkipped,
    BudgetSpent,
    NothingRecorded,
    Interrupted,
    Unexpected,
}
