using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Research;

internal sealed record ToolOutcome(
    string Result,
    ResearchEnd? End = null,
    long? Journal = null,
    string? Refusal = null,
    Shown? Shown = null
)
{
    private static readonly string[] RefusalOpenings = ["Refused", "Not finished"];

    public static ToolOutcome Answer(string result) =>
        RefusalOpenings.Any(opening => result.StartsWith(opening, StringComparison.Ordinal))
            ? throw new InvalidOperationException($"A refusal needs its reason for the work log: answer it with Refused. ({result})")
            : new(result);

    public static ToolOutcome Showing(string result, Shown shown) => new(result, Shown: shown);

    public static ToolOutcome Refused(ActionRefusal reason, string result) => new(result, Refusal: KebabCase.Of(reason));

    public static ToolOutcome Refused(ResearchRefusal reason, string result) => new(result, Refusal: KebabCase.Of(reason));

    public static ToolOutcome Changed(string result, long journal) => new(result, Journal: journal);

    public static ToolOutcome Ends(ResearchEnd end) => new("", end);
}
