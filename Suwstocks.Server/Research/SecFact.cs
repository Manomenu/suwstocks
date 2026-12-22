using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record SecFact(
    DateOnly? Start,
    DateOnly End,
    [property: JsonPropertyName("val")] decimal Value,
    [property: JsonPropertyName("accn")] string AccessionNumber,
    [property: JsonPropertyName("fy")] int? FiscalYear,
    [property: JsonPropertyName("fp")] string? FiscalPeriod,
    string Form,
    DateOnly Filed,
    string? Frame
);
