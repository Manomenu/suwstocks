using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Suwstocks.Twins.OpenRouter;

internal static partial class DefaultResearch
{
    public const int TurnDelayMs = 1000;

    private const string Researched = "HLVD";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static bool Asks(JsonElement body) =>
        body.TryGetProperty("tools", out var tools)
        && tools.ValueKind == JsonValueKind.Array
        && tools.EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString()).ToHashSet() is var names
        && names.Contains("list_filings")
        && names.Contains("finish");

    public static ModelTurn Next(JsonElement body)
    {
        var messages = body.GetProperty("messages").EnumerateArray().ToList();
        var answered = messages.Count(message => Role(message) == "assistant");
        var researched = messages.Any(message =>
            Role(message) == "user" && Text(message).Contains($"({Researched})", StringComparison.Ordinal)
        );
        var filings = Filings(messages);
        var judged = Judged(body, messages);
        var turn = (answered, researched, filings) switch
        {
            (0, _, _) => ModelTurn.CallsTool("list_filings", "{}"),
            (1, true, { Annual: { } annual, Current: { } current }) => ModelTurn.CallsTools(Read(annual), Read(current)),
            (2, true, { Annual: { } annual, Current: { } current }) => ModelTurn.CallsTools(
                Observe("shares-outstanding", null, 41_250_000m, annual),
                Observe("net-debt", null, 63_800_000m, annual),
                Observe("revenue-engine-share", "Kalibracja i subskrypcje oprogramowania", 29m, annual),
                Happened(current)
            ),
            (3, true, _) when judged is var (@event, assumption) => ModelTurn.CallsTools(
                Judge(@event, assumption),
                Open(@event, assumption)
            ),
            (_, true, _) => Finish(
                "Z raportu rocznego 10-K zapisano liczbę akcji, dług netto i udział kalibracji i subskrypcji w przychodach za 2025, a z raportu 8-K program skupu akcji."
            ),
            _ => Finish("Bliźniak nie ma przykładowych faktów tej spółki: nic nie zapisano."),
        };
        return turn with { DelayMs = TurnDelayMs };
    }

    private static string Role(JsonElement message) => message.GetProperty("role").GetString() ?? "";

    private static string Text(JsonElement message) =>
        message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String ? content.GetString() ?? "" : "";

    private static (JsonObject? Annual, JsonObject? Current) Filings(List<JsonElement> messages)
    {
        var listed = messages.FirstOrDefault(message => Role(message) == "tool");
        if (listed.ValueKind != JsonValueKind.Object)
        {
            return (null, null);
        }
        try
        {
            var filings = JsonNode.Parse(Text(listed)) as JsonArray ?? [];
            JsonObject? Of(string form)
            {
                return filings.OfType<JsonObject>().FirstOrDefault(filing => filing["form"]?.GetValue<string>() == form);
            }
            return (Of("10-K"), Of("8-K"));
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static ScriptedCall Read(JsonObject filing) =>
        new("read_filing", Json(new { accessionNumber = filing["accessionNumber"]?.GetValue<string>() }));

    private static object Source(JsonObject filing) =>
        new
        {
            url = filing["url"]?.GetValue<string>(),
            kind = "filing",
            title = $"{filing["form"]?.GetValue<string>()} z {filing["filingDate"]?.GetValue<string>()}",
            publishedOn = filing["filingDate"]?.GetValue<string>(),
        };

    private static ScriptedCall Observe(string indicator, string? engine, decimal number, JsonObject filing) =>
        new(
            "record_observation",
            Json(
                new
                {
                    indicator,
                    subject = engine is null ? null : new { name = engine },
                    period = "2025",
                    value = new { number },
                    source = Source(filing),
                }
            )
        );

    private static ScriptedCall Happened(JsonObject filing) =>
        new(
            "record_event",
            Json(
                new
                {
                    kind = "capital",
                    title = "Program skupu akcji do 40 mln USD",
                    occurredOn = "2026-11-17",
                    source = Source(filing),
                }
            )
        );

    private static (long Event, long Assumption)? Judged(JsonElement body, List<JsonElement> messages)
    {
        var judges = body.GetProperty("tools")
            .EnumerateArray()
            .Any(tool => tool.GetProperty("function").GetProperty("name").GetString() == "assign_verdict");
        var assumption = messages
            .Where(message => Role(message) == "user")
            .Select(message => AssumptionId().Match(Text(message)))
            .FirstOrDefault(found => found.Success);
        var @event = messages
            .Where(message => Role(message) == "tool")
            .Select(message => EventId().Match(Text(message)))
            .LastOrDefault(found => found.Success);
        return judges && assumption is not null && @event is not null
            ? (
                long.Parse(@event.Groups[1].Value, CultureInfo.InvariantCulture),
                long.Parse(assumption.Groups[1].Value, CultureInfo.InvariantCulture)
            )
            : null;
    }

    private static ScriptedCall Judge(long @event, long assumption) =>
        new(
            "assign_verdict",
            Json(
                new
                {
                    @event,
                    verdict = "supports",
                    assumption,
                    reason = "Skup akcji za 40 mln USD pokazuje, że spółka ma wolną gotówkę.",
                }
            )
        );

    private static ScriptedCall Open(long @event, long assumption) =>
        new(
            "open_thread",
            Json(
                new
                {
                    @event,
                    assumption,
                    title = "Skup akcji",
                    summary = "Zarząd ogłosił skup akcji do 40 mln USD, finansowany z gotówki.",
                }
            )
        );

    [GeneratedRegex(@"assumption (\d+)")]
    private static partial Regex AssumptionId();

    [GeneratedRegex(@"Done: event (\d+)")]
    private static partial Regex EventId();

    private static ModelTurn Finish(string summary) => ModelTurn.CallsTool("finish", Json(new { summary }));

    private static string Json(object value) => JsonSerializer.Serialize(value, Web);
}
