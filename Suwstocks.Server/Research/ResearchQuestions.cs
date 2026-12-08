using System.Globalization;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Server.Research;

internal static class ResearchQuestions
{
    public static IReadOnlyList<ResearchQuestion> Of(CompanyThesis thesis, CompanyKnowledge knowledge)
    {
        List<(QuestionKind Kind, string? Subject, string Asked)> asked =
        [
            .. thesis.Assumptions.Select(one =>
                (
                    QuestionKind.Assumption,
                    (string?)one.Claim,
                    string.Create(CultureInfo.InvariantCulture, $"Did anything touch assumption {one.Id}: {one.Claim}?")
                )
            ),
            .. Competitors(knowledge)
                .Select(rival =>
                    (
                        QuestionKind.Competitor,
                        (string?)$"{rival.Company.Name} ({rival.Company.Ticker})",
                        $"What did the competitor {rival.Company.Name} ({rival.Company.Ticker}) do in {rival.Arena ?? "what it competes with the company in"}?"
                    )
                ),
            .. Named(knowledge.RevenueEngines)
                .Select(name => (QuestionKind.RevenueEngine, (string?)name, $"What changed in the revenue engine \"{name}\"?")),
            .. Named(knowledge.CostLines)
                .Select(name => (QuestionKind.CostLine, (string?)name, $"What changed in the cost line \"{name}\"?")),
            .. Named(knowledge.Initiatives)
                .Select(name => (QuestionKind.Initiative, (string?)name, $"How did the initiative \"{name}\" move on?")),
            (QuestionKind.Legal, null, "Did anyone sue the company or open proceedings against it?"),
            (QuestionKind.Announcement, null, "What did the company announce?"),
            (QuestionKind.PriceMove, null, "Did the price move unusually, and why?"),
            (QuestionKind.OutsideThesis, null, "Did anything important happen that no assumption covers?"),
        ];
        return [.. asked.Select((one, index) => new ResearchQuestion(index + 1, one.Kind, one.Subject, one.Asked))];
    }

    public static IEnumerable<(Company Company, string? Arena)> Competitors(CompanyKnowledge knowledge) =>
        knowledge.Competitors.SelectMany(rival =>
            rival.Competitor is { } company ? [(company, ArenaOf(rival))] : Array.Empty<(Company Company, string? Arena)>()
        );

    private static string? ArenaOf(Fundamental rival) =>
        rival
            .Slots.Where(slot => slot.Indicator == Indicator.CompetitorArena)
            .SelectMany(slot => slot.Observations)
            .FirstOrDefault(observation => observation.Status == ObservationStatus.Current)
            ?.Value
            is TextValue { Text: var arena }
            ? arena
            : null;

    private static IEnumerable<string> Named(IReadOnlyList<Fundamental> fundamentals) =>
        fundamentals.Select(one => one.Name?.Trim() ?? "").Where(name => name.Length > 0);
}
