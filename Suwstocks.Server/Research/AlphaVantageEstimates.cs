using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record AlphaVantageEstimates(
    IReadOnlyList<AlphaVantageEstimate>? Estimates,
    string? Information,
    string? Note,
    [property: JsonPropertyName("Error Message")] string? ErrorMessage
);
