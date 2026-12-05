namespace Suwstocks.Twins.Slack;

internal sealed class SlackSeed
{
    public string Token { get; init; } = "";

    public List<SlackSeedChannel> Channels { get; init; } = [];
}
