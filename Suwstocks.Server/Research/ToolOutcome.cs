namespace Suwstocks.Server.Research;

internal sealed record ToolOutcome(string Result, ResearchEnd? End = null, long? Journal = null)
{
    public static ToolOutcome Answer(string result) => new(result);

    public static ToolOutcome Changed(string result, long journal) => new(result, Journal: journal);

    public static ToolOutcome Ends(ResearchEnd end) => new("", end);
}
