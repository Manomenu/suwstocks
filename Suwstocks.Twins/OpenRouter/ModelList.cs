namespace Suwstocks.Twins.OpenRouter;

internal static class ModelList
{
    public static object Listed(OpenRouterState state) =>
        new
        {
            Data = state
                .Models.Select(model => new { Id = model, Pricing = Pricing(OpenRouterState.PricePerToken, OpenRouterState.PricePerToken) })
                .Append(new { Id = "anthropic/claude-opus-5.5", Pricing = Pricing(0.000004m, 0.00002m) }),
        };

    private static Dictionary<string, string> Pricing(decimal prompt, decimal completion) =>
        new()
        {
            ["prompt"] = Text(prompt),
            ["completion"] = Text(completion),
            ["web_search"] = "0.01",
            ["input_cache_read"] = Text(prompt / 20),
            ["input_cache_write"] = Text(prompt * 1.25m),
            ["input_cache_write_1h"] = Text(prompt * 2),
        };

    private static string Text(decimal price) => price.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture);
}
