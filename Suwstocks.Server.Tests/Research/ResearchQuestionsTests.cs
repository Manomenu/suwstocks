using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchQuestionsTests
{
    [Fact]
    public void A_research_of_a_company_with_a_thesis_asks_about_every_cost_line()
    {
        var thesis = new CompanyThesis(new NoThesisYet(), Rethink: false, Assumptions: [], Proposals: []);
        var knowledge = new CompanyKnowledge(
            RevenueEngines: [],
            CostLines: [new Fundamental("Płace", Competitor: null, Slots: [])],
            Result: [],
            Competitors: [],
            Initiatives: [],
            Capital: [],
            Management: [],
            CompetitorOf: [],
            Factors: [],
            Promises: []
        );

        var asked = ResearchQuestions.Of(thesis, knowledge)[0];

        Assert.Equal((QuestionKind.CostLine, "Płace"), (asked.Kind, asked.Subject));
        Assert.Equal("What changed in the cost line \"Płace\"?", asked.Asked);
    }
}
