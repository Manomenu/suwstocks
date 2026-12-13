using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Perplexity;

internal sealed record PerplexityReply(HttpStatusCode Status, string Text)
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
