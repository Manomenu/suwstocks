using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record AlphaVantageTranscript(
    IReadOnlyList<AlphaVantageTurn>? Transcript,
    string? Information,
    string? Note,
    [property: JsonPropertyName("Error Message")] string? ErrorMessage
);
