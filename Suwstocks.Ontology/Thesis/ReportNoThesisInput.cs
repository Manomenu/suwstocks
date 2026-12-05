using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ReportNoThesisInput(string Company, string? Reason) : IActionInput;
