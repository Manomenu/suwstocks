using System.Diagnostics;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal static class ResearchFailures
{
    public static ResearchFailure Of(ModelFailure failure) =>
        failure switch
        {
            ModelFailure.NotConfigured => ResearchFailure.ModelNotConfigured,
            ModelFailure.OutOfCredits => ResearchFailure.ModelOutOfCredits,
            ModelFailure.RateLimited => ResearchFailure.ModelRateLimited,
            ModelFailure.Rejected => ResearchFailure.ModelRejected,
            ModelFailure.Unavailable => ResearchFailure.ModelUnavailable,
            ModelFailure.PriceUnknown => ResearchFailure.ModelPriceUnknown,
            _ => throw new UnreachableException($"The model failure {failure} has no research failure: add it here."),
        };

    public static ResearchFailure Of(SecFailure failure) =>
        failure switch
        {
            SecFailure.NotConfigured => ResearchFailure.SecNotConfigured,
            SecFailure.UnknownTicker => ResearchFailure.SecUnknownCompany,
            SecFailure.Refused => ResearchFailure.SecRefused,
            SecFailure.NotFound or SecFailure.Unavailable => ResearchFailure.SecUnavailable,
            _ => throw new UnreachableException($"The SEC failure {failure} has no research failure: add it here."),
        };

    public static ResearchFailure Of(NewsFailure failure) =>
        failure switch
        {
            NewsFailure.NotConfigured => ResearchFailure.NewsNotConfigured,
            NewsFailure.RateLimited => ResearchFailure.NewsRateLimited,
            NewsFailure.Unavailable => ResearchFailure.NewsUnavailable,
            _ => throw new UnreachableException($"The news failure {failure} has no research failure: add it here."),
        };

    public static ResearchFailure Of(PriceFailure failure) =>
        failure switch
        {
            PriceFailure.NotConfigured => ResearchFailure.PricesNotConfigured,
            PriceFailure.UnknownTicker => ResearchFailure.PricesUnknownCompany,
            PriceFailure.RateLimited => ResearchFailure.PricesRateLimited,
            PriceFailure.Unavailable => ResearchFailure.PricesUnavailable,
            _ => throw new UnreachableException($"The price failure {failure} has no research failure: add it here."),
        };
}
