using System.Text.Json.Serialization;

namespace Suwstocks.Server.Basics;

internal sealed record AlphaVantageAnswer(
    [property: JsonPropertyName("estimates")] IReadOnlyList<AlphaVantageRow>? Estimates,
    [property: JsonPropertyName("Information")] string? Information,
    [property: JsonPropertyName("Note")] string? Note,
    [property: JsonPropertyName("Error Message")] string? Error
);
