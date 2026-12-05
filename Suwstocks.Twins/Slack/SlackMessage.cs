using System.Text.Json.Serialization;

namespace Suwstocks.Twins.Slack;

internal sealed record SlackMessage(
    string Type,
    string User,
    string Text,
    string Ts,
    [property: JsonPropertyName("bot_id")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BotId
);
