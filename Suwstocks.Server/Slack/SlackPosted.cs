namespace Suwstocks.Server.Slack;

internal sealed record SlackPosted(string? Ts, SlackFailure? Failure)
{
    public static SlackPosted Success(string ts) => new(ts, null);

    public static SlackPosted Failed(SlackFailure failure) => new(null, failure);
}
