namespace Suwstocks.Twins.AlphaVantage;

internal static class SampleEstimates
{
    private const string Year = "fiscal year";
    private const string Quarter = "fiscal quarter";

    public static readonly IReadOnlyDictionary<string, IReadOnlyList<TwinEstimate>> All = new Dictionary<
        string,
        IReadOnlyList<TwinEstimate>
    >(StringComparer.OrdinalIgnoreCase)
    {
        ["HLVD"] =
        [
            new("2027-12-31", Year, 512_400_000m, 488_000_000m, 541_000_000m, 9, 3.41m, 3.05m, 3.80m, 10, 3.22m, 6, 1),
            new("2026-12-31", Year, 461_800_000m, 455_200_000m, 470_100_000m, 9, 2.95m, 2.88m, 3.02m, 10, 2.81m, 5, 0),
            new("2027-03-31", Quarter, 117_900_000m, 113_000_000m, 122_400_000m, 7, 0.74m, 0.66m, 0.81m, 8, 0.71m, 2, 1),
            new("2026-12-31", Quarter, 124_600_000m, 121_000_000m, 128_300_000m, 8, 0.83m, 0.78m, 0.88m, 9, 0.79m, 4, 0),
            new("2026-09-30", Quarter, 113_500_000m, 110_200_000m, 116_900_000m, 8, 0.71m, 0.66m, 0.75m, 9, 0.70m, null, null),
            new("2026-06-30", Quarter, 108_100_000m, 105_000_000m, 111_300_000m, 8, 0.66m, 0.62m, 0.70m, 9, 0.65m, null, null),
            new("2025-12-31", Quarter, 109_700_000m, 106_400_000m, 112_500_000m, 7, 0.68m, 0.63m, 0.72m, 8, 0.69m, null, null),
            new("2025-09-30", Quarter, 99_800_000m, 97_100_000m, 102_600_000m, 7, 0.61m, 0.57m, 0.65m, 8, 0.60m, null, null),
        ],
    };
}
