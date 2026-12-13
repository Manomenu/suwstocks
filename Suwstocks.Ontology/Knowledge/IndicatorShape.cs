using System.Diagnostics;
using System.Globalization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public static class IndicatorShape
{
    public static string Of(Indicator indicator)
    {
        var rule = IndicatorRule.Of(indicator);
        return $"{KebabCase.Of(indicator)} takes {ValueOf(rule)} and {PeriodOf(rule.Period)}";
    }

    private static string ValueOf(IndicatorRule rule) =>
        rule.Kind switch
        {
            ValueKind.Text => "text (value.text)",
            ValueKind.Money => "an amount in US dollars (value.number)",
            ValueKind.Percent => string.Create(
                CultureInfo.InvariantCulture,
                $"a percentage from {rule.Lowest} to {rule.Highest}, never an amount (value.number)"
            ),
            ValueKind.Count => "a whole number (value.number)",
            ValueKind.Year => "a year such as 2015 (value.number)",
            ValueKind.Flag => "true or false (value.flag)",
            ValueKind.Stage => "a stage (value.stage)",
            ValueKind.Number => "a number in the unit the factor's name gives, such as 4.5 for copper in US dollars a pound (value.number)",
            _ => throw new UnreachableException($"The value kind {rule.Kind} has no description."),
        };

    private static string PeriodOf(PeriodShape period) =>
        period switch
        {
            PeriodShape.None => "no period",
            PeriodShape.YearOrQuarter => "a period such as 2025 or 2025-Q3",
            PeriodShape.Year => "a period such as 2025",
            _ => throw new UnreachableException($"The period shape {period} has no description."),
        };
}
