using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record FinishResearchInput(
    long Run,
    ResearchFailure? Failure = null,
    int Facts = 0,
    int Events = 0,
    int Documents = 0,
    string? Reason = null,
    int News = 0,
    IReadOnlyList<ResearchAnswer>? Answers = null,
    int? BackDays = null,
    int Searches = 0,
    bool SearchUnavailable = false
) : IActionInput;
