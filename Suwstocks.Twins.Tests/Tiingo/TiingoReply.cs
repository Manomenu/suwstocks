using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Tiingo;

internal sealed record TiingoReply(HttpStatusCode Status, string Text)
{
    public JsonElement Json
    {
        get
        {
            using var document = JsonDocument.Parse(Text);
            return document.RootElement.Clone();
        }
    }
}
