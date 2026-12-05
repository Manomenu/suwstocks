using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Api;

namespace Suwstocks.Server.Tests;

internal static class Calls
{
    public static string FreshTicker() => new(RandomNumberGenerator.GetItems<char>("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 5));

    public static async Task<HttpResponseMessage> RunAsync(HttpClient client, string action, object input, string? actor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/actions/{action}") { Content = JsonContent.Create(input) };
        if (actor is not null)
        {
            request.Headers.Add(ActionEndpoints.ActorHeader, actor);
        }
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static Task<HttpResponseMessage> FollowAsync(HttpClient client, string ticker, string? actor = null) =>
        RunAsync(client, "start-following-company", new { ticker, name = $"Company {ticker}" }, actor);

    public static async Task<string?> RefusalOf(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return problem.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static async Task<JournalEntry[]> HistoryAsync(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<JournalEntry[]>($"/api/companies/{ticker}/history", TestContext.Current.CancellationToken) ?? [];

    public static Task<Company?> CompanyAsync(HttpClient client, string ticker) =>
        client.GetFromJsonAsync<Company?>($"/api/companies/{ticker}", TestContext.Current.CancellationToken);
}
