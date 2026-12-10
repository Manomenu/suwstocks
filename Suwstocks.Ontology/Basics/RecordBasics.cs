using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Basics;

public sealed class RecordBasics : ActionDefinition<RecordBasicsInput>
{
    public override ActionName Name => ActionName.RecordBasics;

    public override string Description =>
        "Records the basics check of a company, computed by the app's code from the SEC filings, the price, the NYSE size breakpoints and the analysts' consensus, never by a model: an answer for every style condition and every red flag, and the consensus forecasts it read. Only the app runs it; Claude cannot.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.BasicsCheck;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        RecordBasicsInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Company) is not { } ticker)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, ticker, cancellationToken) is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (!IsComplete(input))
        {
            return Refuse(ActionRefusal.BasicsIncomplete);
        }
        var check = await BasicsStore.AddCheckAsync(scope, input with { Company = ticker.Value }, cancellationToken);
        return Done(ticker.Value, new JournalSubject(JournalSubjectKind.BasicsCheck, check));
    }

    private static bool IsComplete(RecordBasicsInput input) =>
        input.Answers.Select(answer => answer.Rule).Order().SequenceEqual(Enum.GetValues<BasicsRule>())
        && input.Answers.All(answer =>
            BasicsKinds.Fits(answer.Rule, answer.Verdict)
            && answer.Verdict == BasicsVerdict.NoData == (answer.Gap is not null)
            && (answer.Position is null or (>= 0 and <= IssuanceBreakpoints.Top))
        )
        && (input.Breakpoints is null || input.Breakpoints.IsComplete);
}
