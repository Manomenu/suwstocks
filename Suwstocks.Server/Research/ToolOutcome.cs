namespace Suwstocks.Server.Research;

internal sealed record ToolOutcome(string Result, ResearchEnd? End = null)
{
    public static ToolOutcome Answer(string result) => new(result);

    public static ToolOutcome Ends(ResearchEnd end) => new("", end);
}
