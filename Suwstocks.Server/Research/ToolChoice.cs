namespace Suwstocks.Server.Research;

internal sealed record ToolChoice(string Type, ToolChoiceFunction Function)
{
    public static ToolChoice Of(string name) => new("function", new ToolChoiceFunction(name));
}
