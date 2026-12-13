using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;

namespace Suwstocks.Twins.Sec;

internal static partial class SecEndpoints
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
        routes.MapPost("/twin/insider-filings", (TwinInsiderFiling filing, SecState state) =>
        {
            state.Seed(filing);
            return Results.NoContent();
        });
        routes.MapDelete("/twin/insider-filings", (SecState state) =>
        {
            state.ForgetInsiderFilings();
            return Results.NoContent();
        });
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
        if (host == "www" && OwnershipPath().Match(path) is { Success: true } ownership)
        {
            return
                state
                    .InsiderFilingsOf(long.Parse(ownership.Groups["cik"].Value, CultureInfo.InvariantCulture))
                    .FirstOrDefault(filing => filing.Folder == ownership.Groups["folder"].Value)
                    is { } seeded
                ? Results.Text(OwnershipDocument.Of(seeded), "application/xml")
                : Results.Content(NotFoundPage, "text/html", statusCode: StatusCodes.Status404NotFound);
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
        if (host == "data" && SubmissionsPath().Match(path) is { Success: true } submissions)
        {
            var seeded = state.InsiderFilingsOf(long.Parse(submissions.Groups["cik"].Value, CultureInfo.InvariantCulture));
            if (seeded.Count > 0)
            {
                return Results.Text(WithInsiderFilings(sample, seeded), "application/json");
            }
        }
        return Results.Stream(sample, ContentTypes.TryGetContentType(path, out var type) ? type : "application/octet-stream");
    }

    private static string WithInsiderFilings(Stream sample, IReadOnlyList<TwinInsiderFiling> seeded)
    {
        var submissions = JsonNode.Parse(sample) ?? new JsonObject();
        if (submissions["filings"]?["recent"] is not JsonObject recent)
        {
            return submissions.ToJsonString();
        }
        foreach (var filing in seeded.Reverse())
        {
            var fields = new Dictionary<string, JsonNode>(StringComparer.Ordinal)
            {
                ["accessionNumber"] = filing.Accession,
                ["filingDate"] = OwnershipDocument.Day(filing.FiledOn),
                ["reportDate"] = OwnershipDocument.Day(filing.Transactions.Min(transaction => transaction.Date)),
                ["form"] = "4",
                ["core_type"] = "4",
                ["size"] = 4096,
                ["isXBRL"] = 0,
                ["isInlineXBRL"] = 0,
                ["primaryDocument"] = "xslF345X06/form4.xml",
                ["primaryDocDescription"] = "FORM 4",
            };
            foreach (var (field, values) in recent)
            {
                (values as JsonArray)?.Insert(0, fields.TryGetValue(field, out var value) ? value : "");
            }
        }
        return submissions.ToJsonString();
    }

    [GeneratedRegex(@"^submissions/CIK(?<cik>\d{10})\.json$")]
    private static partial Regex SubmissionsPath();

    [GeneratedRegex(@"^Archives/edgar/data/(?<cik>\d+)/(?<folder>\d+)/(xslF345X\d+/)?form4\.xml$")]
    private static partial Regex OwnershipPath();
}
