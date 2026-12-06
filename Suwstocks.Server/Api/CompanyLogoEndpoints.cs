using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Logos;

namespace Suwstocks.Server.Api;

internal static class CompanyLogoEndpoints
{
    public const string Route = "/api/logos/{ticker}";

    public static void MapCompanyLogos(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/logos/{ticker}", Read).ExcludeFromDescription();

    private static async Task<Results<FileContentHttpResult, NotFound>> Read(
        string ticker,
        LogoClient logos,
        HttpContext context,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(ticker) is not { } known || await logos.ReadAsync(known, cancellationToken) is not { } png)
        {
            return TypedResults.NotFound();
        }
        context.Response.Headers.CacheControl = "public, max-age=86400";
        return TypedResults.File(png, "image/png");
    }
}
