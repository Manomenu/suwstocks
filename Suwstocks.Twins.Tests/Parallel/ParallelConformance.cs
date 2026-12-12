using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Parallel;

public abstract class ParallelConformance
{
    private static readonly string[] OneQuery = ["Apple"];

    internal abstract ParallelTarget Target { get; }

    [Fact]
    public async Task A_fast_search_answers_at_most_the_results_asked_for_each_with_a_url_and_excerpts_and_counts_one_search()
    {
        var reply = await ParallelWire.SearchAsync(Target, Target.Key, ParallelWire.Search("Apple iPhone suppliers", 5));

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var results = reply.Json.GetProperty("results").EnumerateArray().ToList();
        Assert.InRange(results.Count, 1, 5);
        Assert.All(results, result =>
        {
            Assert.True(Uri.IsWellFormedUriString(result.GetProperty("url").GetString(), UriKind.Absolute));
            Assert.Equal(JsonValueKind.Array, result.GetProperty("excerpts").ValueKind);
        });
        Assert.Contains(reply.Json.GetProperty("usage").EnumerateArray(), usage =>
            usage.GetProperty("name").GetString() == "sku_search" && usage.GetProperty("count").GetInt32() == 1
        );
    }

    [Fact]
    public async Task A_request_with_a_wrong_key_is_refused_as_unauthorized()
    {
        var reply = await ParallelWire.SearchAsync(Target, "not-a-key", ParallelWire.Search("Apple", 5));

        Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
    }

    [Fact]
    public async Task Max_results_beside_the_queries_instead_of_in_the_advanced_settings_is_a_validation_error()
    {
        var reply = await ParallelWire.SearchAsync(Target, Target.Key, new { search_queries = OneQuery, max_results = 5 });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reply.Status);
        Assert.Equal("Request validation error", reply.Json.GetProperty("error").GetProperty("message").GetString());
    }
}
