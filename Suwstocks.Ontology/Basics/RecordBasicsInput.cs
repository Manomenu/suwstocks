using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

public sealed record RecordBasicsInput(
    string Company,
    BasicsFiling? Filing,
    IReadOnlyList<BasicsAnswerInput> Answers,
    IssuanceBreakpoints? Breakpoints = null,
    string? Reason = null
) : IActionInput;
