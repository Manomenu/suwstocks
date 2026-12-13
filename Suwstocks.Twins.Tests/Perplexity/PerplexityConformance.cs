using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Perplexity;

public abstract class PerplexityConformance
{
    internal abstract PerplexityTarget Target { get; }

    [Fact]
    public async Task A_fast_search_answers_at_most_the_results_asked_for_each_with_a_url_a_title_and_a_snippet()
    {
        var reply = await PerplexityWire.SearchAsync(Target, Target.Key, PerplexityWire.Search("Apple iPhone suppliers", 5));

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var results = reply.Json.GetProperty("results").EnumerateArray().ToList();
        Assert.InRange(results.Count, 1, 5);
        Assert.All(results, result =>
        {
            Assert.True(Uri.IsWellFormedUriString(result.GetProperty("url").GetString(), UriKind.Absolute));
            Assert.Equal(JsonValueKind.String, result.GetProperty("title").ValueKind);
            Assert.Equal(JsonValueKind.String, result.GetProperty("snippet").ValueKind);
        });
        Assert.Equal(JsonValueKind.String, reply.Json.GetProperty("id").ValueKind);
    }

    [Fact]
    public async Task A_request_with_a_wrong_key_is_refused_as_unauthorized()
    {
        var reply = await PerplexityWire.SearchAsync(Target, "not-a-key", PerplexityWire.Search("Apple", 5));

        Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
    }

    [Fact]
    public async Task More_than_twenty_results_of_a_fast_search_is_a_bad_request_with_the_error_in_its_body()
    {
        var reply = await PerplexityWire.SearchAsync(Target, Target.Key, PerplexityWire.Search("Apple", 21));

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal(400, reply.Json.GetProperty("error").GetProperty("code").GetInt32());
    }
}
