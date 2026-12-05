namespace Suwstocks.Twins.Tests.Slack;

internal static class RealSlackTarget
{
    public const string TokenVariable = "SLACK_CONFORMANCE_TOKEN";
    public const string ChannelVariable = "SLACK_CONFORMANCE_CHANNEL";

    public static string? SkipReason(Func<string, string?> environment)
    {
        var missing = new[] { TokenVariable, ChannelVariable }.Where(name => string.IsNullOrEmpty(environment(name))).ToList();
        return missing.Count == 0
            ? null
            : $"the real Slack run needs {string.Join(" and ", missing)}: set both to run the conformance suite against the real Slack (docs/development.md)";
    }

    public static SlackTarget From(Func<string, string?> environment) =>
        new(new Uri("https://slack.com/api/"), environment(TokenVariable) ?? "", environment(ChannelVariable) ?? "");
}
