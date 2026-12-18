using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Suwstocks.Twins.OpenRouter;

internal static partial class DefaultResearch
{
    private const string ListedFilings = "[{\"accessionNumber\"";

    public const int TurnDelayMs = 1000;

    private const string Researched = "HLVD";

    private const string NewsLine = "- news ";

    private const int EndedAfterDays = 70;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static bool Asks(JsonElement body) =>
        OfferedTools.Names(body) is var names && names.Contains("list_filings") && names.Contains("finish");

    public static ModelTurn Next(JsonElement body)
    {
        var messages = body.GetProperty("messages").EnumerateArray().ToList();
        var answered = messages.Count(message => Role(message) == "assistant");
        var researched = messages.Any(message =>
            Role(message) == "user" && Text(message).Contains($"({Researched})", StringComparison.Ordinal)
        );
        var filings = Filings(messages);
        var judged = Judged(body, messages);
        var moves = Judges(body) ? Moves(messages) : [];
        var movesFrom = researched ? 4 : 1;
        var turn = (answered, researched, filings) switch
        {
            _ when ToldToRead(messages) => Sources(messages) is [_, ..] sources
                ? ModelTurn.CallsTools([.. sources.Select(Read)])
                : ModelTurn.CallsTool("list_filings", "{}"),
            _ when moves.Count > 0 && answered == movesFrom => RecordMoves(moves, KnownEvents(messages)),
            _ when moves.Count > 0 && answered == movesFrom + 1 && Assumption(messages) is { } judgedAgainst => JudgeMoves(
                moves,
                MoveEvents(moves, messages),
                judgedAgainst,
                KnownEvents(messages)
            ),
            _ when moves.Count > 0 && answered == movesFrom + 2 && LooksBack(body) && Ended(moves, messages) is [_, ..] ended =>
                ModelTurn.CallsTools([
                    .. ended.Select(thread => new ScriptedCall(
                        "close_thread",
                        Json(
                            new
                            {
                                thread,
                                @as = "resolved",
                                reason = "The story of this move has ended.",
                            }
                        )
                    )),
                ]),
            (0, _, _) => ModelTurn.CallsTool("list_filings", "{}"),
            (1, true, { Annual: { } annual, Current: { } current }) => ModelTurn.CallsTools(Read(annual), Read(current)),
            (2, true, { Annual: { } annual, Current: { } current }) => ModelTurn.CallsTools(
                Observe("shares-outstanding", null, 41_250_000m, annual),
                Observe("net-debt", null, 63_800_000m, annual),
                Observe("revenue-engine-share", "Calibration and software subscriptions", 29m, annual),
                Happened(current)
            ),
            (1, true, { Annual: { } annual, Current: null }) => ModelTurn.CallsTools(Read(annual)),
            (2, true, { Annual: { } annual, Current: null }) => ModelTurn.CallsTools(
                Observe("shares-outstanding", null, 41_250_000m, annual),
                Observe("net-debt", null, 63_800_000m, annual),
                Observe("revenue-engine-share", "Kalibracja i subskrypcje oprogramowania", 29m, annual)
            ),
            (3, true, _) when judged is var (@event, assumption) => ModelTurn.CallsTools(
                Judge(@event, assumption),
                Open(@event, assumption)
            ),
            (_, true, _) => Finish(
                "From the 10-K annual report: the share count, the net debt and the share of calibration and subscriptions in 2025 revenue; from the 8-K report: the share buyback program.",
                messages,
                moves.Count > 0
            ),
            _ when moves.Count > 0 => Finish("Judged the unusual price moves.", messages, movesFound: true),
            _ => Finish("The twin has no sample facts for this company: nothing was recorded.", messages, movesFound: false),
        };
        return turn with { DelayMs = TurnDelayMs };
    }

    private static string Role(JsonElement message) => message.GetProperty("role").GetString() ?? "";

    private static string Text(JsonElement message) =>
        message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String ? content.GetString() ?? "" : "";

    private static bool ToldToRead(List<JsonElement> messages) =>
        messages
            .AsEnumerable()
            .Reverse()
            .SkipWhile(message => Role(message) == "user")
            .TakeWhile(message => Role(message) == "tool")
            .Any(message => Text(message).Contains("may be named not found only after reading", StringComparison.Ordinal));

    private static readonly string[] SourceForms = ["DEF 14A", "10-K", "20-F", "40-F"];

    private static List<JsonObject> Sources(List<JsonElement> messages)
    {
        var listed = messages.FirstOrDefault(message =>
            Role(message) == "tool" && Text(message).TrimStart().StartsWith(ListedFilings, StringComparison.Ordinal)
        );
        if (listed.ValueKind != JsonValueKind.Object)
        {
            return [];
        }
        try
        {
            var filings = (JsonNode.Parse(Text(listed)) as JsonArray ?? []).OfType<JsonObject>().ToList();
            return
            [
                .. SourceForms
                    .Select(form => filings.FirstOrDefault(filing => filing["form"]?.GetValue<string>() == form))
                    .OfType<JsonObject>(),
            ];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static (JsonObject? Annual, JsonObject? Current) Filings(List<JsonElement> messages)
    {
        var listed = messages.FirstOrDefault(message =>
            Role(message) == "tool" && Text(message).TrimStart().StartsWith(ListedFilings, StringComparison.Ordinal)
        );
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

    private static object Source(JsonObject filing, object evidence) =>
        new
        {
            url = filing["url"]?.GetValue<string>(),
            kind = "filing",
            title = $"{filing["form"]?.GetValue<string>()} of {filing["filingDate"]?.GetValue<string>()}",
            publishedOn = filing["filingDate"]?.GetValue<string>(),
            evidence,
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
                    source = Source(
                        filing,
                        new
                        {
                            kind = "explanation",
                            words = $"The {indicator} figure for fiscal year 2025 in the annual report's segment table.",
                        }
                    ),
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
                    title = "Share buyback program of up to USD 40 million",
                    occurredOn = "2026-11-17",
                    source = Source(
                        filing,
                        new { kind = "quote", words = "The Board authorized the repurchase of up to $40 million of common stock." }
                    ),
                }
            )
        );

    private static bool Judges(JsonElement body) => OfferedTools.Names(body).Contains("assign_verdict");

    private static bool LooksBack(JsonElement body) => OfferedTools.Names(body).Contains("close_thread");

    private static List<long> Ended(List<JsonObject> moves, List<JsonElement> messages)
    {
        var today = messages
            .Where(message => Role(message) == "user")
            .Select(message => Today().Match(Text(message)))
            .FirstOrDefault(found => found.Success);
        if (today is null)
        {
            return [];
        }
        var endedBefore = DateOnly.Parse(today.Groups[1].Value, CultureInfo.InvariantCulture).AddDays(-EndedAfterDays);
        var opened = messages
            .Where(message => Role(message) == "tool")
            .Select(message => ThreadId().Match(Text(message)))
            .Where(found => found.Success)
            .Select(found => long.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture))
            .TakeLast(moves.Count);
        return
        [
            .. moves
                .Zip(opened)
                .Where(pair => DateOnly.Parse(pair.First["day"]?.GetValue<string>() ?? "", CultureInfo.InvariantCulture) < endedBefore)
                .Select(pair => pair.Second),
        ];
    }

    private static long? Assumption(List<JsonElement> messages) =>
        messages
            .Where(message => Role(message) == "user")
            .Select(message => AssumptionId().Match(Text(message)))
            .FirstOrDefault(found => found.Success)
            is { } found
            ? long.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)
            : null;

    private static List<JsonObject> Moves(List<JsonElement> messages) =>
        [
            .. messages
                .Where(message => Role(message) == "user")
                .SelectMany(message => Text(message).Split('\n'))
                .Where(line => line.StartsWith("- {", StringComparison.Ordinal))
                .Select(line => JsonNode.Parse(line[2..]) as JsonObject)
                .OfType<JsonObject>(),
        ];

    private static Dictionary<string, (long Id, string Title)> KnownEvents(List<JsonElement> messages) =>
        messages
            .Where(message => Role(message) == "user")
            .SelectMany(message => KnownEvent().Matches(Text(message)))
            .GroupBy(found => found.Groups[2].Value)
            .ToDictionary(
                day => day.Key,
                day => (long.Parse(day.First().Groups[1].Value, CultureInfo.InvariantCulture), day.First().Groups[3].Value.Trim())
            );

    private static ModelTurn RecordMoves(List<JsonObject> moves, Dictionary<string, (long Id, string Title)> known) =>
        ModelTurn.CallsTools([
            .. moves
                .Where(move => move["event"] is null)
                .Select(move =>
                {
                    var day = move["day"]?.GetValue<string>() ?? "";
                    var change = move["change"]?.GetValue<decimal>() ?? 0;
                    return new ScriptedCall(
                        "record_event",
                        Json(
                            new
                            {
                                kind = "price-move",
                                title = $"Price {change.ToString("+0.0;-0.0", CultureInfo.InvariantCulture)}% in one day",
                                occurredOn = day,
                                source = move["source"],
                                cause = known.TryGetValue(day, out var cause) ? cause.Id : (long?)null,
                            }
                        )
                    );
                }),
        ]);

    private static List<long> MoveEvents(List<JsonObject> moves, List<JsonElement> messages)
    {
        var recorded = messages
            .Where(message => Role(message) == "tool")
            .Select(message => EventId().Match(Text(message)))
            .Where(found => found.Success)
            .Select(found => long.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture))
            .TakeLast(moves.Count(move => move["event"] is null))
            .GetEnumerator();
        return [.. moves.Select(move => move["event"]?.GetValue<long>() ?? (recorded.MoveNext() ? recorded.Current : 0))];
    }

    private static ModelTurn JudgeMoves(
        List<JsonObject> moves,
        List<long> events,
        long assumption,
        Dictionary<string, (long Id, string Title)> known
    ) =>
        ModelTurn.CallsTools([
            .. moves.SelectMany(
                (move, index) =>
                {
                    var day = move["day"]?.GetValue<string>() ?? "";
                    var falls = (move["change"]?.GetValue<decimal>() ?? 0) < 0;
                    var why = known.TryGetValue(day, out var cause)
                        ? $"Cause: {cause.Title}."
                        : "Found no cause in the events or in the company's documents.";
                    return new[]
                    {
                        new ScriptedCall(
                            "assign_verdict",
                            Json(
                                new
                                {
                                    @event = events[index],
                                    verdict = falls ? "pressures" : "supports",
                                    assumption,
                                    reason = why,
                                }
                            )
                        ),
                        new ScriptedCall(
                            "open_thread",
                            Json(
                                new
                                {
                                    @event = events[index],
                                    assumption,
                                    title = $"Price move {day}",
                                    summary = why,
                                    state = falls ? "under-pressure" : null,
                                }
                            )
                        ),
                    };
                }
            ),
        ]);

    private static (long Event, long Assumption)? Judged(JsonElement body, List<JsonElement> messages)
    {
        var judges = Judges(body);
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
                    reason = "A USD 40 million share buyback shows the company has spare cash.",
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
                    title = "Share buyback",
                    summary = "Management announced a share buyback of up to USD 40 million, paid from cash.",
                }
            )
        );

    [GeneratedRegex(@"assumption (\d+)")]
    private static partial Regex AssumptionId();

    [GeneratedRegex(@"- event (\d+) \((\d{4}-\d{2}-\d{2}), [a-z-]+\): (.+)")]
    private static partial Regex KnownEvent();

    [GeneratedRegex(@"Today is (\d{4}-\d{2}-\d{2})")]
    private static partial Regex Today();

    [GeneratedRegex(@"in thread (\d+)")]
    private static partial Regex ThreadId();

    [GeneratedRegex(@"Done: event (\d+)")]
    private static partial Regex EventId();

    private static ModelTurn Finish(string summary, List<JsonElement> messages, bool movesFound)
    {
        var task = string.Join('\n', messages.Where(message => Role(message) == "user").Select(Text));
        var suit = task.Split('\n')
            .Where(line => line.StartsWith(NewsLine, StringComparison.Ordinal) && line.Contains(" suit", StringComparison.Ordinal))
            .Select(line => JsonNode.Parse(line[NewsLine.Length..])?["headline"]?.GetValue<string>())
            .FirstOrDefault(headline => headline is not null);
        var answers = Question()
            .Matches(task)
            .Select(found =>
            {
                var asked = found.Groups[2].Value;
                var (hit, answer) = asked switch
                {
                    _ when asked.Contains("sue", StringComparison.Ordinal) && suit is not null => (
                        true,
                        $"A lawsuit described in the news: {suit}."
                    ),
                    _ when asked.Contains("price move", StringComparison.Ordinal) && movesFound => (
                        true,
                        "The price moved unusually; the moves are judged above."
                    ),
                    _ => (false, "Nothing new in this research."),
                };
                return new
                {
                    question = int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture),
                    found = hit,
                    answer,
                };
            })
            .ToList();
        string[] notFound =
        [
            .. Required()
                .Matches(task)
                .Concat(NeitherRecorded().Matches(string.Join('\n', messages.Select(Text))))
                .SelectMany(found => found.Groups[1].Value.Split("; "))
                .Distinct(StringComparer.Ordinal),
        ];
        return ModelTurn.CallsTool(
            "finish",
            Json(
                answers.Count == 0
                    ? new { summary, notFound }
                    : new
                    {
                        summary,
                        answers,
                        notFound,
                    }
            )
        );
    }

    [GeneratedRegex(@"named in finish's notFound: (.+?); and, for each revenue engine")]
    private static partial Regex Required();

    [GeneratedRegex(@"Not finished: the facts (.+?) are neither recorded nor listed")]
    private static partial Regex NeitherRecorded();

    [GeneratedRegex(@"^- question (\d+): (.+)$", RegexOptions.Multiline)]
    private static partial Regex Question();

    private static string Json(object value) => JsonSerializer.Serialize(value, Web);
}
