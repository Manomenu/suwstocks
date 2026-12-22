using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Sec;

public abstract partial class SecConformance
{
    internal abstract SecTarget Target { get; }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d{10}-\d{2}-\d{6}$")]
    private static partial System.Text.RegularExpressions.Regex AccessionNumber();

    [Fact]
    public async Task The_ticker_file_maps_the_ticker_to_its_number_and_name()
    {
        var reply = await SecWire.TickersAsync(Target, Target.UserAgent);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var row = reply
            .Json.EnumerateObject()
            .Select(entry => entry.Value)
            .Single(entry => entry.GetProperty("ticker").GetString() == Target.Ticker);
        Assert.Equal(JsonValueKind.Number, row.GetProperty("cik_str").ValueKind);
        Assert.Equal(Target.Cik, row.GetProperty("cik_str").GetInt32());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task The_submissions_list_the_recent_filings_as_parallel_arrays_and_their_primary_document_is_served()
    {
        var reply = await SecWire.SubmissionsAsync(Target, Target.PaddedCik);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var body = reply.Json;
        Assert.Equal(JsonValueKind.String, body.GetProperty("cik").ValueKind);
        Assert.Contains(Target.Ticker, body.GetProperty("tickers").EnumerateArray().Select(ticker => ticker.GetString()));
        var recent = body.GetProperty("filings").GetProperty("recent");
        string[] columns = ["accessionNumber", "filingDate", "reportDate", "form", "primaryDocument", "primaryDocDescription"];
        var count = recent.GetProperty("accessionNumber").GetArrayLength();
        Assert.All(columns, column => Assert.Equal(count, recent.GetProperty(column).GetArrayLength()));
        Assert.All(recent.GetProperty("accessionNumber").EnumerateArray(), number => Assert.Matches(AccessionNumber(), number.GetString()));
        Assert.All(recent.GetProperty("filingDate").EnumerateArray(), date =>
            Assert.True(DateOnly.TryParseExact(date.GetString(), "yyyy-MM-dd", out _), date.GetString())
        );
        var forms = recent.GetProperty("form").EnumerateArray().Select(form => form.GetString()).ToList();
        var annual = forms.IndexOf("10-K");
        Assert.True(annual >= 0, string.Join(", ", forms));

        var document = await SecWire.DocumentAsync(
            Target,
            Target.Cik,
            recent.GetProperty("accessionNumber")[annual].GetString() ?? "",
            recent.GetProperty("primaryDocument")[annual].GetString() ?? ""
        );

        Assert.Equal(HttpStatusCode.OK, document.Status);
        Assert.Equal("text/html", document.ContentType);
    }

    [Fact]
    public async Task The_company_facts_hold_each_figure_by_taxonomy_concept_and_unit()
    {
        var reply = await SecWire.FactsAsync(Target, Target.PaddedCik);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var body = reply.Json;
        Assert.Equal(Target.Cik, body.GetProperty("cik").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("entityName").GetString()));
        Assert.True(body.GetProperty("facts").TryGetProperty("us-gaap", out _));
        var shares = body.GetProperty("facts")
            .GetProperty("dei")
            .GetProperty("EntityCommonStockSharesOutstanding")
            .GetProperty("units")
            .GetProperty("shares");
        Assert.All(shares.EnumerateArray(), fact =>
            Assert.All(["end", "val", "accn", "fy", "fp", "form", "filed"], field => Assert.True(fact.TryGetProperty(field, out _), field))
        );
    }

    [Fact]
    public async Task The_exchange_list_names_its_fields_and_has_nyse_companies_by_number()
    {
        var reply = await SecWire.ExchangesAsync(Target);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var fields = reply.Json.GetProperty("fields").EnumerateArray().Select(field => field.GetString()).ToList();
        var (cik, exchange) = (fields.IndexOf("cik"), fields.IndexOf("exchange"));
        Assert.True(cik >= 0 && exchange >= 0, string.Join(", ", fields));
        Assert.Contains(reply.Json.GetProperty("data").EnumerateArray(), row =>
            row[exchange].GetString() == "NYSE" && row[cik].ValueKind == JsonValueKind.Number
        );
    }

    [Fact]
    public async Task The_archive_of_all_company_facts_is_a_zip()
    {
        var (status, head) = await SecWire.FactsArchiveHeadAsync(Target);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("PK"u8.ToArray(), head);
    }

    [Fact]
    public async Task An_unknown_company_number_is_404()
    {
        var submissions = await SecWire.SubmissionsAsync(Target, "0000000000");
        var facts = await SecWire.FactsAsync(Target, "0000000000");

        Assert.Equal(HttpStatusCode.NotFound, submissions.Status);
        Assert.Equal(HttpStatusCode.NotFound, facts.Status);
    }

    [Fact]
    public async Task A_request_that_does_not_declare_its_user_agent_is_403()
    {
        var reply = await SecWire.TickersAsync(Target, null);

        Assert.Equal(HttpStatusCode.Forbidden, reply.Status);
    }
}
