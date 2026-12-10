using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Parallel;

internal sealed record ParallelReply(HttpStatusCode Status, string Text)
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
