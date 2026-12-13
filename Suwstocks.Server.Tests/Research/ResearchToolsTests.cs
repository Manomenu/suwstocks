using System.Text.Json;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchToolsTests
{
    [Fact]
    public void The_researcher_is_not_offered_an_event_kind_the_code_collects()
    {
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
        };
        var recordEvent = ResearchTools
            .Definitions(json, judges: false, looksBack: false)
            .Select(tool => tool.Function)
            .OfType<ToolDefinition>()
            .Single(tool => tool.Parameters.GetRawText().Contains("\"occurredOn\"", StringComparison.Ordinal));

        var kinds = recordEvent
            .Parameters.GetProperty("properties")
            .GetProperty("kind")
            .GetProperty("enum")
            .EnumerateArray()
            .Select(kind => kind.ValueKind == JsonValueKind.String ? kind.GetString() : null)
            .ToList();

        Assert.Contains("results", kinds);
        Assert.DoesNotContain("insider-trade", kinds);
    }
}
