using System.Diagnostics;
using System.Text.RegularExpressions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

internal sealed partial record IndicatorRule(FundamentalPart Part, ValueKind Kind, PeriodShape Period, bool Accumulates = false)
{
    public static IndicatorRule Of(Indicator indicator) =>
        indicator switch
        {
            Indicator.RevenueEnginePayer => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None),
            Indicator.RevenueEngineOffering => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None),
            Indicator.RevenueEngineShare => new(FundamentalPart.RevenueEngine, ValueKind.Percent, PeriodShape.YearOrQuarter),
            Indicator.RevenueEngineGrowth => new(FundamentalPart.RevenueEngine, ValueKind.Percent, PeriodShape.YearOrQuarter),
            Indicator.CompetitorStrength => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorWeakness => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorArena => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorFinding => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None, Accumulates: true),
            Indicator.InitiativeStage => new(FundamentalPart.Initiative, ValueKind.Stage, PeriodShape.Year),
            Indicator.SharesOutstanding => new(FundamentalPart.Capital, ValueKind.Count, PeriodShape.YearOrQuarter),
            Indicator.NetDebt => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.CashReturned => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.AcquisitionSpending => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.Leader => new(FundamentalPart.Management, ValueKind.Text, PeriodShape.None),
            Indicator.LeaderFounder => new(FundamentalPart.Management, ValueKind.Flag, PeriodShape.None),
            Indicator.LeaderSince => new(FundamentalPart.Management, ValueKind.Year, PeriodShape.None),
            Indicator.ManagementShareholding => new(FundamentalPart.Management, ValueKind.Percent, PeriodShape.YearOrQuarter),
            _ => throw new UnreachableException($"The indicator {indicator} has no rule: add its part, kind and period here."),
        };

    public static IReadOnlyList<Indicator> InPart(FundamentalPart part) =>
        [.. Enum.GetValues<Indicator>().Where(one => Of(one).Part == part)];

    [GeneratedRegex(@"^\d{4}(-Q[1-4])?$")]
    private static partial Regex YearOrQuarter();

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex Year();

    public bool TryPeriod(string? text, out string? period)
    {
        period = string.IsNullOrWhiteSpace(text) ? null : text.Trim().ToUpperInvariant();
        return Period switch
        {
            PeriodShape.None => period is null,
            PeriodShape.YearOrQuarter => period is not null && YearOrQuarter().IsMatch(period),
            PeriodShape.Year => period is not null && Year().IsMatch(period),
            _ => throw new UnreachableException($"The period shape {Period} has no check."),
        };
    }

    public bool SubjectFits(SlotSubject? subject, Ticker company) =>
        Part switch
        {
            FundamentalPart.RevenueEngine or FundamentalPart.Initiative => subject is { Ticker: null }
                && !string.IsNullOrWhiteSpace(subject.Name),
            FundamentalPart.Competitor => Ticker.Parse(subject?.Ticker) is { } rival && rival != company,
            FundamentalPart.Capital or FundamentalPart.Management => subject is null,
            _ => throw new UnreachableException($"The part {Part} has no subject rule."),
        };

    public ObservationValue? Checked(ObservationValue? value)
    {
        if (value is null)
        {
            return null;
        }
        var text = string.IsNullOrWhiteSpace(value.Text) ? null : value.Text.Trim();
        var only = value with { Text = text };
        var number = value.Number;
        var fits = Kind switch
        {
            ValueKind.Text => text is not null && only == new ObservationValue(Text: text),
            ValueKind.Money or ValueKind.Percent => number is not null && only == new ObservationValue(Number: number),
            ValueKind.Count => number is >= 0 && number % 1 == 0 && only == new ObservationValue(Number: number),
            ValueKind.Year => number is >= 1000 and <= 9999 && number % 1 == 0 && only == new ObservationValue(Number: number),
            ValueKind.Flag => value.Flag is not null && only == new ObservationValue(Flag: value.Flag),
            ValueKind.Stage => value.Stage is not null && only == new ObservationValue(Stage: value.Stage),
            _ => throw new UnreachableException($"The value kind {Kind} has no check."),
        };
        return fits ? only : null;
    }
}
