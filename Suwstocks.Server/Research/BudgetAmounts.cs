using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class BudgetAmounts
{
    public decimal First { get; init; }

    public decimal Daily { get; init; }

    public ModelThinking Thinking { get; init; }
}
