namespace Suwstocks.Ontology.Basics;

public sealed record BasicsSummary(string Ticker, int Flags)
{
    public static BasicsSummary Of(string ticker, IReadOnlyList<BasicsAnswer> answers) =>
        new(ticker, answers.Count(answer => answer.Verdict == BasicsVerdict.Flag));
}
