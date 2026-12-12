using Microsoft.AspNetCore.StaticFiles;

namespace Suwstocks.Twins.Sec;

internal static class SecEndpoints
{
    private const string UndeclaredTool =
        "<html><head><title>SEC.gov | Request Originates from an Undeclared Automated Tool</title></head><body><h1>Your Request Originates from an Undeclared Automated Tool</h1><p>Please declare your traffic by updating your user agent to include company specific information.</p></body></html>";

    private const string RateExceeded =
        "<html><head><title>SEC.gov | Request Rate Threshold Exceeded</title></head><body><h1>Request Rate Threshold Exceeded</h1><p>Your access will be limited for 10 minutes.</p></body></html>";

    private const string NoSuchKey =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Error><Code>NoSuchKey</Code><Message>The specified key does not exist.</Message></Error>";

    private const string NotFoundPage = "<html><head><title>SEC.gov | File Not Found Error Alert (404)</title></head><body></body></html>";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public static void MapSec(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/www/{**path}", (string path, HttpContext context, SecState state) => Serve("www", path, context, state));
        routes.MapGet("/data/{**path}", (string path, HttpContext context, SecState state) => Serve("data", path, context, state));
        routes.MapPost("/twin/companies", (TwinCompany company, SecSeeds seeds) => Results.Json(new { cik = seeds.Seed(company) }));
    }

    private static Stream? Sample(string file) => typeof(SecEndpoints).Assembly.GetManifestResourceStream($"sec/{file}");

    private static IResult Serve(string host, string path, HttpContext context, SecState state)
    {
        state.CountRequest();
        if (string.IsNullOrWhiteSpace(context.Request.Headers.UserAgent.ToString()))
        {
            return Results.Content(UndeclaredTool, "text/html", statusCode: StatusCodes.Status403Forbidden);
        }
        if (state.Throttled)
        {
            return Results.Content(RateExceeded, "text/html", statusCode: StatusCodes.Status403Forbidden);
        }
        var seeds = context.RequestServices.GetRequiredService<SecSeeds>();
        if (seeds.Serve(host, path, Sample) is var (body, seededType))
        {
            return Results.Bytes(body, seededType);
        }
        var sample = Sample($"{host}/{path}");
        if (sample is null)
        {
            return host == "data"
                ? Results.Content(NoSuchKey, "application/xml", statusCode: StatusCodes.Status404NotFound)
                : Results.Content(NotFoundPage, "text/html", statusCode: StatusCodes.Status404NotFound);
        }
        return Results.Stream(sample, ContentTypes.TryGetContentType(path, out var type) ? type : "application/octet-stream");
    }
}
