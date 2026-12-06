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
    CompetitorStrength,
    CompetitorWeakness,
    CompetitorArena,
    CompetitorFinding,
    InitiativeStage,
    SharesOutstanding,
    NetDebt,
    CashReturned,
    AcquisitionSpending,
    Leader,
    LeaderFounder,
    LeaderSince,
    ManagementShareholding,
}
