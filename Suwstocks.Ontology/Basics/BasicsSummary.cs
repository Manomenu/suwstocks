namespace Suwstocks.Ontology.Basics;

public sealed record BasicsSummary(string Ticker, StyleFit Style, int Flags)
{
    public static BasicsSummary Of(string ticker, IReadOnlyList<BasicsAnswer> answers)
    {
        var style = answers.Where(answer => answer.Kind == BasicsKind.Style).ToList();
        var fit =
            style.Any(answer => answer.Verdict == BasicsVerdict.DoesNotFit) ? StyleFit.DoesNotFit
            : style.All(answer => answer.Verdict == BasicsVerdict.Fits) ? StyleFit.Fits
            : StyleFit.Unknown;
        return new BasicsSummary(ticker, fit, answers.Count(answer => answer.Verdict == BasicsVerdict.Flag));
    }
}
