namespace Suwstocks.Twins.Slack;

internal sealed class SlackState(string token, TimeProvider? time = null)
{
    private const string BotUser = "U0TWINBOT";
    private const string BotId = "B0TWINBOT";

    private readonly Lock gate = new();
    private readonly Dictionary<string, SlackChannel> channels = [];
    private readonly HashSet<string> failing = [];
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private long lastMicroseconds;
    private int requestCount;

    public string Token { get; } = token;

    public int RequestCount => Volatile.Read(ref requestCount);

    public static SlackState From(SlackSeed seed)
    {
        var state = new SlackState(seed.Token);
        foreach (var channel in seed.Channels)
        {
            state.AddChannel(channel.Id, channel.Name);
        }
        return state;
    }

    public SlackState AddChannel(string id, string name)
    {
        lock (gate)
        {
            channels[id] = new SlackChannel(id, name);
        }
        return this;
    }

    public SlackState AddMessage(string channelId, string text)
    {
        lock (gate)
        {
            channels[channelId].Messages.Add(NewMessage(text, null));
        }
        return this;
    }

    public SlackState FailChannel(string channelId)
    {
        lock (gate)
        {
            failing.Add(channelId);
        }
        return this;
    }

    public IReadOnlyList<SlackMessage> History(string channelId)
    {
        lock (gate)
        {
            return channels.TryGetValue(channelId, out var channel) ? [.. Enumerable.Reverse(channel.Messages)] : [];
        }
    }

    internal void CountRequest() => Interlocked.Increment(ref requestCount);

    internal bool IsFailing(string channelId)
    {
        lock (gate)
        {
            return failing.Contains(channelId);
        }
    }

    internal string? ChannelIdOf(string idOrName)
    {
        lock (gate)
        {
            return channels.ContainsKey(idOrName)
                ? idOrName
                : channels.Values.FirstOrDefault(channel => channel.Name == idOrName.TrimStart('#'))?.Id;
        }
    }

    internal bool Knows(string channelId)
    {
        lock (gate)
        {
            return channels.ContainsKey(channelId);
        }
    }

    internal SlackPostedMessage Post(string channelId, string text)
    {
        lock (gate)
        {
            var message = NewMessage(text, BotId);
            channels[channelId].Messages.Add(message);
            return new SlackPostedMessage(channelId, message);
        }
    }

    private SlackMessage NewMessage(string text, string? botId)
    {
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds() * 1000;
        lastMicroseconds = Math.Max(lastMicroseconds + 1, now);
        var ts = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{lastMicroseconds / 1_000_000}.{lastMicroseconds % 1_000_000:D6}"
        );
        return new SlackMessage("message", BotUser, text, ts, botId);
    }
}
