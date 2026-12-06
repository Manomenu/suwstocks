using System.Net;
using System.Net.Http.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Tests.Companies;

public sealed class CompanyActionsTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    [Fact]
    public async Task A_company_added_with_its_name_is_known_and_listed_but_not_followed()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        await Calls.RunAsync(client, "add-company", new { ticker = ticker.ToLowerInvariant(), name = "  Acme Corp  " });
        var listed = await client.GetFromJsonAsync<Company[]>("/api/companies", TestContext.Current.CancellationToken);

        Assert.Equal(new Company(ticker, "Acme Corp", Followed: false), await Calls.CompanyAsync(client, ticker.ToLowerInvariant()));
        Assert.Contains(new Company(ticker, "Acme Corp", Followed: false), listed ?? []);
    }

    [Fact]
    public async Task A_company_without_an_accepted_thesis_cannot_be_followed()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);

        var response = await Calls.RunAsync(client, "start-following-company", new { ticker });

        Assert.Equal("thesis-missing", await Calls.RefusalOf(response));
        Assert.False((await Calls.CompanyAsync(client, ticker))?.Followed);
    }

    [Fact]
    public async Task A_company_no_longer_followed_stays_known_and_can_be_followed_again_by_its_ticker_alone()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);

        await Calls.RunAsync(client, "stop-following-company", new { ticker });
        var stopped = await Calls.CompanyAsync(client, ticker);
        var again = await Calls.RunAsync(client, "start-following-company", new { ticker });

        Assert.False(stopped?.Followed);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.True((await Calls.CompanyAsync(client, ticker))?.Followed);
    }

    [Fact]
    public async Task The_history_of_a_company_lists_its_actions_newest_first()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);
        await Calls.RunAsync(client, "stop-following-company", new { ticker, reason = "thesis broken" });

        var history = await Calls.HistoryWithoutResearchAsync(client, ticker);

        Assert.Equal(
            [ActionName.StopFollowingCompany, ActionName.ChangeThesis, ActionName.AddCompany],
            history.Select(entry => entry.Action)
        );
        Assert.Equal("thesis broken", history[0].Reason);
    }

    [Theory]
    [InlineData("add-company", "NOT A TICKER", "Acme", "ticker-invalid")]
    [InlineData("add-company", "NEWCO", null, "company-name-missing")]
    [InlineData("start-following-company", "NEWCO", null, "company-unknown")]
    [InlineData("stop-following-company", "NEWCO", null, "company-unknown")]
    public async Task An_action_whose_conditions_fail_is_refused_with_its_reason(string action, string ticker, string? name, string reason)
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var unknown = ticker == "NEWCO" ? Calls.FreshTicker() : ticker;

        var response = await Calls.RunAsync(client, action, new { ticker = unknown, name });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(reason, await Calls.RefusalOf(response));
    }

    [Fact]
    public async Task Stopping_a_company_that_is_not_followed_is_refused()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);
        await Calls.RunAsync(client, "stop-following-company", new { ticker });

        var again = await Calls.RunAsync(client, "stop-following-company", new { ticker });

        Assert.Equal("company-not-followed", await Calls.RefusalOf(again));
    }

    [Fact]
    public async Task An_agent_may_not_stop_following_a_company()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);

        var response = await Calls.RunAsync(client, "stop-following-company", new { ticker }, actor: "agent");

        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(response));
        Assert.True((await Calls.CompanyAsync(client, ticker))?.Followed);
    }
}
