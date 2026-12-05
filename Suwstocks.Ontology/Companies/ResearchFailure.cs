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
    SecNotConfigured,
    SecUnknownCompany,
    SecRefused,
    SecUnavailable,
    PricesNotConfigured,
    PricesUnknownCompany,
    PricesRateLimited,
    PricesUnavailable,
    MoveNotJudged,
    TurnLimit,
    Interrupted,
    Unexpected,
}
