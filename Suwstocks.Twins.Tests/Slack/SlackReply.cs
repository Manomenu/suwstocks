using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Slack;

internal sealed record SlackReply(HttpStatusCode Status, JsonElement Body)
{
    public bool Ok => Body.GetProperty("ok").GetBoolean();

    public string Error => Body.GetProperty("error").GetString() ?? "";

    public string Ts => Body.GetProperty("ts").GetString() ?? "";

    public IEnumerable<string> HistoryTexts =>
        Body.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("text").GetString() ?? "");
}
