using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Research;

internal sealed record ToolOutcome(string Result, ResearchEnd? End = null, long? Journal = null, string? Refusal = null)
{
    public static ToolOutcome Answer(string result) => new(result);

    public static ToolOutcome Refused(ActionRefusal reason, string result) => new(result, Refusal: KebabCase.Of(reason));

    public static ToolOutcome Refused(ResearchRefusal reason, string result) => new(result, Refusal: KebabCase.Of(reason));

    public static ToolOutcome Changed(string result, long journal) => new(result, Journal: journal);

    public static ToolOutcome Ends(ResearchEnd end) => new("", end);
}
