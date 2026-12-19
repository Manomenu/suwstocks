namespace Suwstocks.Twins.OpenRouter;

internal sealed record ModelTurn(
    ModelTurnKind Kind,
    string Text = "",
    IReadOnlyList<ScriptedCall>? Calls = null,
    int Status = 200,
    int DelayMs = 0,
    string? Company = null,
    decimal? Cost = null,
    int? PromptTokens = null,
    int? CacheWriteTokens = null,
    int? CacheReadTokens = null,
    int? OutputTokens = null,
    int Searches = 0,
    string? Code = null
)
{
    public static ModelTurn Says(string text) => new(ModelTurnKind.Says, text);

    public static ModelTurn CallsTool(string name, string arguments) => CallsTools(new ScriptedCall(name, arguments));

    public static ModelTurn CallsTools(params ScriptedCall[] calls) => new(ModelTurnKind.CallsTools, Calls: calls);

    public static ModelTurn Refuses(string text) => new(ModelTurnKind.Refuses, text);

    public static ModelTurn Fails(int status, string message) => new(ModelTurnKind.Fails, message, Status: status);

    public static ModelTurn FailsDuringGeneration(string message) => new(ModelTurnKind.FailsDuringGeneration, message);

    public static ModelTurn Pauses() => new(ModelTurnKind.Pauses);
}
