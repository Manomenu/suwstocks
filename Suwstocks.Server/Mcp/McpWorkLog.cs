using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Suwstocks.Ontology.Actions;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Mcp;

internal static partial class McpWorkLog
{
    private static readonly string[] CompanyFields = ["company", "ticker"];

    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Around(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next,
        IReadOnlySet<string> reads
    ) =>
        async (context, cancellationToken) =>
        {
            var log = (
                context.Services ?? throw new InvalidOperationException("The MCP call has no services")
            ).GetRequiredService<WorkLogStore>();
            var at = log.Now;
            var clock = Stopwatch.StartNew();
            var result = await next(context, cancellationToken);
            await log.WriteAsync(LineOf(at, context.Params, result, reads.Contains(context.Params?.Name ?? ""), clock.ElapsedMilliseconds));
            return result;
        };

    private static WorkLine LineOf(DateTimeOffset at, CallToolRequestParams? call, CallToolResult result, bool read, long ms)
    {
        var arguments = call?.Arguments is { } given ? JsonSerializer.SerializeToElement(given) : (JsonElement?)null;
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        var shown = result.IsError == true ? null : Parsed(text);
        var journal =
            !read
            && shown is { ValueKind: JsonValueKind.Object } entry
            && entry.TryGetProperty("id", out var id)
            && id.TryGetInt64(out var number)
                ? number
                : (long?)null;
        return new WorkLine(
            at,
            Actor.Claude,
            WorkStep.ToolCall,
            Tool: call?.Name,
            Company: arguments is { } input ? CompanyOf(input) : null,
            Input: journal is null ? arguments : null,
            Items: read ? ItemsOf(shown) : null,
            Bytes: Encoding.UTF8.GetByteCount(text),
            Refusal: result.IsError == true ? RefusalOf(text) : null,
            Journal: journal,
            Ms: ms
        );
    }

    private static JsonElement? Parsed(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? ItemsOf(JsonElement? shown) =>
        shown switch
        {
            { ValueKind: JsonValueKind.Array } list => list.GetArrayLength(),
            { ValueKind: JsonValueKind.Null } => 0,
            { ValueKind: JsonValueKind.Object } found when IsListsOnly(found) => found
                .EnumerateObject()
                .Sum(field => field.Value.GetArrayLength()),
            null => null,
            _ => 1,
        };

    private static bool IsListsOnly(JsonElement found) =>
        found.EnumerateObject().Any() && found.EnumerateObject().All(field => field.Value.ValueKind == JsonValueKind.Array);

    private static string? CompanyOf(JsonElement arguments)
    {
        foreach (var scope in new[] { arguments, arguments.TryGetProperty("input", out var input) ? input : default })
        {
            if (scope.ValueKind != JsonValueKind.Object)
            {
                continue;
            }
            foreach (var field in CompanyFields)
            {
                if (scope.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString()?.ToUpperInvariant();
                }
            }
        }
        return null;
    }

    private static ActionRefusal? RefusalOf(string text) =>
        RefusalReason().Match(text) is { Success: true } match
            ? Enum.GetValues<ActionRefusal>()
                .Cast<ActionRefusal?>()
                .FirstOrDefault(reason => KebabCase.Of(reason.GetValueOrDefault()) == match.Groups[1].Value)
            : null;

    [GeneratedRegex(@"^Refused \(([a-z-]+)\)")]
    private static partial Regex RefusalReason();
}
