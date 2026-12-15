using Suwstocks.Ontology.Companies;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Research;

internal sealed class ResearchTally
{
    private readonly HashSet<Uri> documents = [];

    public int Facts { get; private set; }

    public int Events { get; private set; }

    public int Documents => documents.Count;

    public int News { get; set; }

    public int Searches { get; set; }

    public bool SearchUnavailable { get; set; }

    private const int SpikeTimesTypical = 5;
    private const int StepsBeforeSpike = 3;
    private const int ClosingSteps = 2;

    private readonly List<decimal> steps = [];

    public decimal Spent { get; set; }

    public decimal? Budget { get; set; }

    public CostWarning? Step(decimal? cost)
    {
        if (cost is not { } paid)
        {
            return null;
        }
        var typical = steps.Count >= StepsBeforeSpike ? steps.Order().ElementAt(steps.Count / 2) : (decimal?)null;
        steps.Add(paid);
        return paid > Budget ? CostWarning.StepOverBudget
            : paid > typical * SpikeTimesTypical ? CostWarning.StepSpike
            : null;
    }

    public bool Closing
    {
        get => field = field || Spent + ClosingReserve >= Budget;
        private set;
    }

    private decimal ClosingReserve => steps.Count == 0 ? 0 : ClosingSteps * steps.TakeLast(ClosingSteps).Average();

    public BudgetOver Over() =>
        Budget is { } budget && budget > 0
            ? new BudgetOver(Math.Max(0, Spent - budget), Math.Round(Math.Max(0, Spent - budget) / budget * 100, 1))
            : new BudgetOver(0, 0);

    public IReadOnlyList<ResearchAnswer> Answers { get; set; } = [];

    public int? BackDays { get; set; }

    public void Fact(Uri? source) => Count(source, () => Facts++);

    public void Event(Uri? source) => Count(source, () => Events++);

    private void Count(Uri? source, Action add)
    {
        add();
        if (source is not null)
        {
            documents.Add(source);
        }
    }
}
