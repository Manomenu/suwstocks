namespace Suwstocks.Twins.Slack;

internal sealed record SlackPostReply(bool Ok, string Channel, string Ts, SlackMessage Message);
