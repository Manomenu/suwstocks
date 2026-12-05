using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Api;

namespace Suwstocks.Server.Tests.Actions;

public sealed class ActionPipelineTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    [Fact]
    public async Task Every_action_is_listed_once_with_the_actors_who_may_run_it()
    {
        using var client = App.CreateClient();

        var listed = await client.GetFromJsonAsync<ActionListing[]>("/api/actions", TestContext.Current.CancellationToken);

        Assert.NotNull(listed);
        Assert.Equal(Enum.GetValues<ActionName>().Order(), listed.Select(action => action.Name).Order());
        Assert.All(listed, action => Assert.NotEmpty(action.Actors));
    }

    [Fact]
    public async Task An_executed_action_writes_one_entry_that_says_who_what_which_company_and_why()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        var response = await Calls.RunAsync(
            client,
            "start-following-company",
            new
            {
                ticker,
                name = "Acme",
                reason = "a moat worth watching",
            }
        );
        var history = await Calls.HistoryAsync(client, ticker);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single(history);
        Assert.Equal(Actor.Owner, entry.Actor);
        Assert.Equal(ActionName.StartFollowingCompany, entry.Action);
        Assert.Equal(ticker, entry.Company);
        Assert.Equal("a moat worth watching", entry.Reason);
    }

    [Fact]
    public async Task An_action_refused_to_its_actor_changes_nothing_and_writes_no_entry()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        var response = await Calls.FollowAsync(client, ticker, actor: "agent");
        var company = await client.GetAsync($"/api/companies/{ticker}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(response));
        Assert.Equal(HttpStatusCode.NotFound, company.StatusCode);
        Assert.Empty(await Calls.HistoryAsync(client, ticker));
    }

    [Fact]
    public async Task An_action_refused_for_its_conditions_writes_no_entry()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);

        var again = await Calls.FollowAsync(client, ticker);

        Assert.Equal("company-already-followed", await Calls.RefusalOf(again));
        Assert.Single(await Calls.HistoryAsync(client, ticker));
    }

    [Fact]
    public async Task An_actor_the_http_door_does_not_know_is_a_bad_request()
    {
        using var client = App.CreateClient();

        var response = await Calls.FollowAsync(client, Calls.FreshTicker(), actor: "claude");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_door_without_http_runs_an_owner_only_action_for_claude_only_on_the_owners_word()
    {
        database.SkipWhenUnavailable();
        var pipeline = App.Services.GetRequiredService<ActionPipeline>();
        var action = App.Services.GetRequiredService<ActionRegistry>().Actions.OfType<StartFollowingCompany>().Single();
        var ticker = Calls.FreshTicker();
        var input = new StartFollowingCompanyInput(ticker, "Acme");
        var cancellation = TestContext.Current.CancellationToken;

        var asClaude = await pipeline.RunAsync(action, Actor.Claude, input, cancellation);
        var onTheOwnersWord = await pipeline.RunAsync(action, Actor.OwnerViaClaude, input, cancellation);

        Assert.Equal(ActionRefusal.ActorNotAllowed, asClaude.Match<ActionRefusal?>(_ => null, reason => reason));
        Assert.Equal(Actor.OwnerViaClaude, onTheOwnersWord.Match<Actor?>(entry => entry.Actor, _ => null));
    }
}
