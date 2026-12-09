using System.Text.RegularExpressions;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed partial class KeepTranscript : ActionDefinition<KeepTranscriptInput>
{
    public override ActionName Name => ActionName.KeepTranscript;

    public override string Description =>
        "Keeps the app's copy of a company's earnings call transcript of one fiscal quarter, statement by statement (speaker, role, words), so a fact can cite one statement; the researcher keeps it when it first reads the call, and a quarter already kept stays as it was.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Researcher;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        KeepTranscriptInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Company) is not { } company)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, company, cancellationToken) is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (
            !Quarter().IsMatch(input.Quarter ?? "")
            || input.Url is not { IsAbsoluteUri: true, Scheme: "https" or "http", Fragment: "" }
            || input.Statements is not [_, ..]
            || input.Statements.Any(statement => string.IsNullOrWhiteSpace(statement.Speaker) || string.IsNullOrWhiteSpace(statement.Words))
        )
        {
            return Refuse(ActionRefusal.TranscriptInvalid);
        }
        await TranscriptStore.KeepAsync(scope, company.Value, input, cancellationToken);
        return Done(company.Value);
    }

    [GeneratedRegex(@"^\d{4}Q[1-4]$")]
    private static partial Regex Quarter();
}
