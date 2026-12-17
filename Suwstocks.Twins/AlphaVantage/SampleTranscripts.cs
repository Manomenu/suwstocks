namespace Suwstocks.Twins.AlphaVantage;

internal static class SampleTranscripts
{
    public static readonly IReadOnlyList<TwinTranscript> All =
    [
        new(
            "GLNM",
            "2026Q3",
            [
                new("Operator", "Operator", "Welcome to the Glenmar Diagnostics third quarter 2026 earnings call.", "0.5"),
                new(
                    "Nora Glenmar",
                    "CEO",
                    "Our field diagnostics line won its first three utility labs this quarter, the market Halvard has served alone.",
                    "0.6"
                ),
            ]
        ),
        new(
            "HLVD",
            "2026Q3",
            [
                new("Operator", "Operator", "Good day and welcome to the Halvard Instruments third quarter 2026 earnings call.", "0.5"),
                new(
                    "Ingrid Halvard",
                    "CEO",
                    "Calibration software grew to a third of our revenue this quarter, and we raised prices by six percent without losing a single utility customer.",
                    "0.8"
                ),
                new("Tomas Brekke", "CFO", "Gross margin reached 61 percent, and we repurchased 400,000 shares during the quarter.", "0.7"),
                new("Dana Wells", "Analyst", "Can you say how many utilities are piloting the new field sensor?", "0.5"),
                new("Ingrid Halvard", "CEO", "Twelve utilities are piloting it, and we expect the first paid rollouts next year.", "0.7"),
            ]
        ),
        new(
            "HLVD",
            "2026Q2",
            [
                new("Operator", "Operator", "Welcome to the Halvard Instruments second quarter 2026 earnings call.", "0.5"),
                new(
                    "Ingrid Halvard",
                    "CEO",
                    "Demand from utilities stayed strong, and the field sensor entered its pilot with four customers.",
                    "0.7"
                ),
            ]
        ),
    ];
}
