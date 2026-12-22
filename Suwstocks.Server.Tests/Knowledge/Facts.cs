using System.Net.Http.Json;
using System.Security.Cryptography;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Tests.Knowledge;

internal static class Facts
{
    public static object Filing(string name = "10-Q") => Source("filing", name);

    public static object Press(string name = "news") => Source("press", name);

    public static object Source(string kind, string name) =>
        new
        {
            url = $"https://example.com/{name}/{Convert.ToHexString(RandomNumberGenerator.GetBytes(6))}",
            kind,
            title = name,
            publishedOn = "2025-10-28",
            evidence = new { kind = "quote", words = "The figure as the document states it." },
        };

    public static Task<HttpResponseMessage> ObserveAsync(HttpClient client, object input, string? actor = "agent") =>
        Calls.RunAsync(client, "record-observation", input, actor);

    public static object Share(string ticker, decimal number, object? source, string engine = "Chmura", string period = "2025-Q3") =>
        new
        {
            company = ticker,
            indicator = "revenue-engine-share",
            subject = new { name = engine },
            period,
            value = new { number },
            source,
        };

    private static string AsOfQuery(DateTimeOffset? asOf) =>
        asOf is { } moment ? $"?asOf={Uri.EscapeDataString(moment.ToString("O"))}" : "";

    public static async Task<CompanyKnowledge> KnowledgeAsync(HttpClient client, string ticker, DateTimeOffset? asOf = null) =>
        await client.GetFromJsonAsync<CompanyKnowledge>(
            $"/api/companies/{ticker}/knowledge{AsOfQuery(asOf)}",
            TestContext.Current.CancellationToken
        ) ?? throw new InvalidOperationException("The knowledge read returned nothing.");

    public static async Task<CompanyEvent[]> EventsAsync(HttpClient client, string ticker, DateTimeOffset? asOf = null) =>
        [.. (await EveryEventAsync(client, ticker, asOf)).Where(@event => @event.MergedAt is null)];

    public static async Task<CompanyEvent[]> EveryEventAsync(HttpClient client, string ticker, DateTimeOffset? asOf = null) =>
        await client.GetFromJsonAsync<CompanyEvent[]>(
            $"/api/companies/{ticker}/events{AsOfQuery(asOf)}",
            TestContext.Current.CancellationToken
        ) ?? [];

    public static async Task<JournalEntry> EntryOf(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JournalEntry>(TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The action returned no journal entry.");

    public static Slot ShareSlot(CompanyKnowledge knowledge) =>
        Assert.Single(knowledge.RevenueEngines).Slots.Single(slot => slot.Indicator == Indicator.RevenueEngineShare);
}
