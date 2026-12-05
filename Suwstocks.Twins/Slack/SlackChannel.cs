namespace Suwstocks.Twins.Slack;

internal sealed class SlackChannel(string id, string name)
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public List<SlackMessage> Messages { get; } = [];
}
