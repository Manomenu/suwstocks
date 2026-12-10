using System.Net;
using System.Net.Http.Json;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Parallel;

namespace Suwstocks.Twins.Tests.Parallel;

public sealed class ParallelTwinTests
{
    private const string Key = "twin-tests";

    [Fact]
    public async Task The_twin_keeps_every_query_it_got_and_answers_one_with_out_of_credits_in_it_with_payment_required()
    {
        await using var twin = RunningTwin.Start([$"--Parallel:ApiKey={Key}"]);
        var target = new ParallelTarget(twin.ParallelBaseAddress, Key);

        var found = await ParallelWire.SearchAsync(target, Key, ParallelWire.Search("halvard customers", 10));
        var refused = await ParallelWire.SearchAsync(target, Key, ParallelWire.Search($"halvard {ParallelEndpoints.OutOfCredits}", 5));
        using var http = new HttpClient();
        var listed = await http.GetFromJsonAsync<string[]>(
            new Uri(twin.ParallelBaseAddress, "twin/searches"),
            TestContext.Current.CancellationToken
        ) ?? [];

        Assert.Equal(10, found.Json.GetProperty("results").GetArrayLength());
        Assert.Equal(HttpStatusCode.PaymentRequired, refused.Status);
        Assert.Equal(["halvard customers", $"halvard {ParallelEndpoints.OutOfCredits}"], listed);
    }
}
