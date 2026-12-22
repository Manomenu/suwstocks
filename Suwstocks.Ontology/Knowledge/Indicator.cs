using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

[JsonConverter(typeof(KebabCaseConverter<Indicator>))]
public enum Indicator
{
    RevenueEnginePayer,
    RevenueEngineOffering,
    RevenueEngineShare,
    RevenueEngineGrowth,
    RevenueEngineUnit,
    RevenueEngineUnits,
    RevenueEngineUnitRevenue,
    RevenueEngineDependsOn,
    CostLineNature,
    CostLineShare,
    CostLineUnitCost,
    CostLineDependsOn,
    Revenue,
    OperatingMargin,
    CompetitorStrength,
    CompetitorWeakness,
    CompetitorArena,
    CompetitorFinding,
    InitiativeStage,
    InitiativeTarget,
    SharesOutstanding,
    NetDebt,
    CashReturned,
    AcquisitionSpending,
    ResearchSpending,
    CapitalSpending,
    Leader,
    LeaderFounder,
    LeaderSince,
    ManagementShareholding,
    FactorLevel,
}
