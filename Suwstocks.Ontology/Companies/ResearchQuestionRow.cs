using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchQuestionRow(long Run, int Position, string Kind, string? Subject, bool Found, string? Answer)
{
    internal ResearchAnswer ToAnswer() => new(KebabCase.Parse<QuestionKind>(Kind), Subject, Found, Answer);
}
