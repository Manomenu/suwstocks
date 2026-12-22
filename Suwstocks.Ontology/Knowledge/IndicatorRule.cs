using System.Diagnostics;
using System.Text.RegularExpressions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

internal sealed partial record IndicatorRule(
    FundamentalPart Part,
    ValueKind Kind,
    PeriodShape Period,
    PercentRange Range = PercentRange.Share,
    bool Accumulates = false
)
{
    public decimal Lowest =>
        Range switch
        {
            PercentRange.Share => 0,
            PercentRange.Change => -100,
            PercentRange.Margin => -10_000,
            _ => throw new UnreachableException($"The percent range {Range} has no lowest value."),
        };

    public decimal Highest => Range == PercentRange.Change ? 10_000 : 100;

    public static IndicatorRule Of(Indicator indicator) =>
        indicator switch
        {
            Indicator.RevenueEnginePayer => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None),
            Indicator.RevenueEngineOffering => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None),
            Indicator.RevenueEngineShare => new(FundamentalPart.RevenueEngine, ValueKind.Percent, PeriodShape.YearOrQuarter),
            Indicator.RevenueEngineGrowth => new(
                FundamentalPart.RevenueEngine,
                ValueKind.Percent,
                PeriodShape.YearOrQuarter,
                PercentRange.Change
            ),
            Indicator.RevenueEngineUnit => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None),
            Indicator.RevenueEngineUnits => new(FundamentalPart.RevenueEngine, ValueKind.Count, PeriodShape.YearOrQuarter),
            Indicator.RevenueEngineUnitRevenue => new(FundamentalPart.RevenueEngine, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.RevenueEngineDependsOn => new(FundamentalPart.RevenueEngine, ValueKind.Text, PeriodShape.None, Accumulates: true),
            Indicator.CostLineNature => new(FundamentalPart.CostLine, ValueKind.Text, PeriodShape.None),
            Indicator.CostLineShare => new(FundamentalPart.CostLine, ValueKind.Percent, PeriodShape.YearOrQuarter),
            Indicator.CostLineUnitCost => new(FundamentalPart.CostLine, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.CostLineDependsOn => new(FundamentalPart.CostLine, ValueKind.Text, PeriodShape.None, Accumulates: true),
            Indicator.Revenue => new(FundamentalPart.Result, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.OperatingMargin => new(FundamentalPart.Result, ValueKind.Percent, PeriodShape.YearOrQuarter, PercentRange.Margin),
            Indicator.CompetitorStrength => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorWeakness => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorArena => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None),
            Indicator.CompetitorFinding => new(FundamentalPart.Competitor, ValueKind.Text, PeriodShape.None, Accumulates: true),
            Indicator.InitiativeStage => new(FundamentalPart.Initiative, ValueKind.Stage, PeriodShape.Year),
            Indicator.InitiativeTarget => new(FundamentalPart.Initiative, ValueKind.Text, PeriodShape.None),
            Indicator.SharesOutstanding => new(FundamentalPart.Capital, ValueKind.Count, PeriodShape.YearOrQuarter),
            Indicator.NetDebt => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.CashReturned => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.AcquisitionSpending => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.ResearchSpending => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.CapitalSpending => new(FundamentalPart.Capital, ValueKind.Money, PeriodShape.YearOrQuarter),
            Indicator.Leader => new(FundamentalPart.Management, ValueKind.Text, PeriodShape.None),
            Indicator.LeaderFounder => new(FundamentalPart.Management, ValueKind.Flag, PeriodShape.None),
            Indicator.LeaderSince => new(FundamentalPart.Management, ValueKind.Year, PeriodShape.None),
            Indicator.ManagementShareholding => new(FundamentalPart.Management, ValueKind.Percent, PeriodShape.YearOrQuarter),
            Indicator.FactorLevel => new(FundamentalPart.Factor, ValueKind.Number, PeriodShape.YearOrQuarter),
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
            FundamentalPart.RevenueEngine or FundamentalPart.CostLine or FundamentalPart.Initiative or FundamentalPart.Factor => subject
                is { Ticker: null }
                && !string.IsNullOrWhiteSpace(subject.Name),
            FundamentalPart.Competitor => Ticker.Parse(subject?.Ticker) is { } rival && rival != company,
            FundamentalPart.Result or FundamentalPart.Capital or FundamentalPart.Management => subject is null,
            _ => throw new UnreachableException($"The part {Part} has no subject rule."),
        };

    public ObservationValue? Checked(ObservationValueInput? value)
    {
        if (value is null)
        {
            return null;
        }
        var text = string.IsNullOrWhiteSpace(value.Text) ? null : value.Text.Trim();
        var only = value with { Text = text };
        return Kind switch
        {
            ValueKind.Text when text is not null && only == new ObservationValueInput(Text: text) => new TextValue(text),
            ValueKind.Money when value.Number is { } number && only == new ObservationValueInput(Number: number) => new NumberValue(number),
            ValueKind.Percent
                when value.Number is { } number
                    && number >= Lowest
                    && number <= Highest
                    && only == new ObservationValueInput(Number: number) => new NumberValue(number),
            ValueKind.Count
                when value.Number is { } number and >= 0 && number % 1 == 0 && only == new ObservationValueInput(Number: number) =>
                new NumberValue(number),
            ValueKind.Year
                when value.Number is { } number and >= 1000 and <= 9999
                    && number % 1 == 0
                    && only == new ObservationValueInput(Number: number) => new NumberValue(number),
            ValueKind.Number when value.Number is { } number && only == new ObservationValueInput(Number: number) => new NumberValue(
                number
            ),
            ValueKind.Flag when value.Flag is { } flag && only == new ObservationValueInput(Flag: flag) => new FlagValue(flag),
            ValueKind.Stage when value.Stage is { } stage && only == new ObservationValueInput(Stage: stage) => new StageValue(stage),
            ValueKind.Text
            or ValueKind.Money
            or ValueKind.Percent
            or ValueKind.Count
            or ValueKind.Year
            or ValueKind.Flag
            or ValueKind.Stage
            or ValueKind.Number => null,
            _ => throw new UnreachableException($"The value kind {Kind} has no check."),
        };
    }
}
