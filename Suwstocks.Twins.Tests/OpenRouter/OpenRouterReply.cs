using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.OpenRouter;

internal sealed record OpenRouterReply(HttpStatusCode Status, JsonElement Body)
{
    public JsonElement Choice => Body.GetProperty("choices")[0];

    public JsonElement Message => Choice.GetProperty("message");

    public string FinishReason => Choice.GetProperty("finish_reason").GetString() ?? "";

    public int ErrorCode => Body.GetProperty("error").GetProperty("code").GetInt32();
}
