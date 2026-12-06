using System.Text.Json;

namespace Suwstocks.Twins.Logos;

internal static class LogoEndpoints
{
    private static readonly Lazy<Dictionary<string, string>> Names = new(ReadNames);

    public static void MapLogos(this IEndpointRouteBuilder routes) => routes.MapGet("/ticker/{ticker}.png", Serve);

    private static IResult Serve(string ticker) =>
        Names.Value.TryGetValue(ticker.ToUpperInvariant(), out var name)
        && typeof(LogoEndpoints).Assembly.GetManifestResourceStream($"logos/{char.ToUpperInvariant(name[0])}.png") is { } letter
            ? Results.Stream(letter, "image/png")
            : Results.Text("not found", "text/plain", statusCode: StatusCodes.Status404NotFound);

    private static Dictionary<string, string> ReadNames()
    {
        using var tickers = typeof(LogoEndpoints).Assembly.GetManifestResourceStream("sec/www/files/company_tickers.json")
            ?? throw new InvalidOperationException("the SEC twin's company_tickers.json is embedded");
        using var document = JsonDocument.Parse(tickers);
        return document
            .RootElement.EnumerateObject()
            .Select(row => row.Value)
            .ToDictionary(row => row.GetProperty("ticker").GetString() ?? "", row => row.GetProperty("title").GetString() ?? "");
    }
}
