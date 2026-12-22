using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Sec;

internal sealed record SecReply(HttpStatusCode Status, string? ContentType, string Text)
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
