using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

public sealed record RecordBasicsInput(
    string Company,
    BasicsFiling? Filing,
    IReadOnlyList<BasicsAnswerInput> Answers,
    IReadOnlyList<ForecastInput> Forecasts,
    IssuanceBreakpoints? Breakpoints = null,
    string? Reason = null
) : IActionInput;
