using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.WorkLog;

internal sealed record WorkLine(
    DateTimeOffset At,
    Actor Actor,
    WorkStep Step,
    string? Tool = null,
    string? Company = null,
    long? Run = null,
    JsonElement? Input = null,
    int? Items = null,
    int? Bytes = null,
    string? Refusal = null,
    long? Journal = null,
    decimal? CostUsd = null,
    int? Searches = null,
    ResearchFailure? Failure = null,
    long? Ms = null,
    decimal? OverBudgetUsd = null,
    decimal? OverBudgetPercent = null,
    CostWarning? Warning = null,
    string? Script = null
);
