namespace Suwstocks.Server.Research;

internal sealed record FinishArguments(
    string? Summary,
    IReadOnlyList<AnswerArguments>? Answers = null,
    IReadOnlyList<OwnQuestionArguments>? OwnQuestions = null,
    IReadOnlyList<string>? NotFound = null
);
