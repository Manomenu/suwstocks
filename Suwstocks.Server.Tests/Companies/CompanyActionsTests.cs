using System.Net;
using System.Net.Http.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Tests.Companies;

public sealed class CompanyActionsTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    [Fact]
    public async Task A_company_added_by_its_ticker_has_its_official_name_whatever_name_is_sent_and_is_listed_and_is_followed_from_that_moment()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();

        await Calls.RunAsync(client, "add-company", new { ticker = "pllm", name = "xd" });
        var listed = await client.GetFromJsonAsync<Company[]>("/api/companies", TestContext.Current.CancellationToken);

        Assert.Equal(new Company("PLLM", "Pellam Signal Corp.", Followed: true), await Calls.CompanyAsync(client, "pllm"));
        Assert.Contains(new Company("PLLM", "Pellam Signal Corp.", Followed: true), listed ?? []);
    }

    [Fact]
    public async Task The_owner_picks_the_budget_of_a_first_research_when_starting_it_and_sets_the_daily_one_and_claude_sets_neither()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var picked = Calls.FreshTicker();
        var byClaude = Calls.FreshTicker();

        await Calls.RunAsync(client, "add-company", new { ticker = picked });
        var added = await BudgetAsync(client, picked);
        await Calls.RunAsync(client, "research-company", new { ticker = picked, budget = "light" });
        await Calls.RunAsync(client, "set-daily-budget", new { ticker = picked, budget = "extended" });
        await Calls.RunAsync(client, "add-company", new { ticker = byClaude });
        var claudeResearches = await Calls.OwnerAsksClaudeAsync(
            App,
            ActionName.ResearchCompany,
            new { ticker = byClaude, budget = "extended" }
        );
        var claudeSets = await Calls.OwnerAsksClaudeAsync(App, ActionName.SetDailyBudget, new { ticker = byClaude, budget = "light" });

        Assert.Equal(new CompanyBudget(BudgetProfile.Recommended, BudgetProfile.Recommended), added);
        Assert.Equal(new CompanyBudget(BudgetProfile.Light, BudgetProfile.Extended), await BudgetAsync(client, picked));
        Assert.NotEqual(true, claudeResearches.IsError);
        Assert.True(claudeSets.IsError);
        Assert.Equal(new CompanyBudget(BudgetProfile.Recommended, BudgetProfile.Recommended), await BudgetAsync(client, byClaude));
    }

    private static Task<CompanyBudget?> BudgetAsync(HttpClient client, string ticker) =>
        client.GetFromJsonAsync<CompanyBudget>($"/api/companies/{ticker}/budget", TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_class_ticker_written_with_a_dot_has_the_official_name_the_list_writes_with_a_dash()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();

        await Calls.RunAsync(client, "add-company", new { ticker = "PLLM.B" });

        Assert.Equal(new Company("PLLM.B", "Pellam Signal Corp.", Followed: true), await Calls.CompanyAsync(client, "PLLM.B"));
    }

    [Fact]
    public async Task A_company_missing_from_the_list_of_listed_companies_is_named_by_its_ticker()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        await Calls.RunAsync(client, "add-company", new { ticker });

        Assert.Equal(new Company(ticker, ticker, Followed: true), await Calls.CompanyAsync(client, ticker));
    }

    [Fact]
    public async Task A_company_is_not_added_while_the_list_of_listed_companies_cannot_be_read()
    {
        database.SkipWhenUnavailable();
        await using var refusing = new TestApp();
        refusing.Twin.Sec.Throttle();
        using var client = refusing.CreateClient();
        var ticker = Calls.FreshTicker();

        var response = await Calls.RunAsync(client, "add-company", new { ticker });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("company-name-unavailable", await Calls.RefusalOf(response));
        var listed = await client.GetFromJsonAsync<Company[]>("/api/companies", TestContext.Current.CancellationToken);
        Assert.DoesNotContain(listed ?? [], company => company.Ticker == ticker);
    }

    [Fact]
    public async Task A_company_without_an_accepted_thesis_can_be_followed_again()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);
        await Calls.RunAsync(client, "stop-following-company", new { ticker });

        var response = await Calls.RunAsync(client, "start-following-company", new { ticker });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await Calls.CompanyAsync(client, ticker))?.Followed);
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
    [InlineData("add-company", "NOT A TICKER", "ticker-invalid")]
    [InlineData("start-following-company", "NEWCO", "company-unknown")]
    [InlineData("stop-following-company", "NEWCO", "company-unknown")]
    public async Task An_action_whose_conditions_fail_is_refused_with_its_reason(string action, string ticker, string reason)
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var unknown = ticker == "NEWCO" ? Calls.FreshTicker() : ticker;

        var response = await Calls.RunAsync(client, action, new { ticker = unknown });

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
