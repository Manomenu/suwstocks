using System.Diagnostics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Replay;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Api;

internal sealed class ReplaySteps(
    ReplayDays days,
    MorningClock mornings,
    MorningStart morningRun,
    CompanyStore companies,
    ResearchStore runs
)
{
    public ReplayState State => new(days.Current?.Day, mornings.Day(TimeProvider.System.GetUtcNow()));

    public Task<ServiceReply<ReplayState, ReplayRefusal>> StartAsync(DateOnly day, CancellationToken cancellationToken) =>
        days.OneAtATimeAsync(() => EnterFirstAsync(day, cancellationToken), cancellationToken);

    public Task<ServiceReply<ReplayState, ReplayRefusal>> NextDayAsync(CancellationToken cancellationToken) =>
        days.OneAtATimeAsync(
            () =>
                days.Current is { } current
                    ? MoveAsync(current.Day.AddDays(1), cancellationToken)
                    : Task.FromResult(Refused(ReplayRefusal.NotStarted)),
            cancellationToken
        );

    public Task<ServiceReply<ReplayState, ReplayRefusal>> GoToAsync(DateOnly day, CancellationToken cancellationToken) =>
        days.OneAtATimeAsync(() => MoveAsync(day, cancellationToken), cancellationToken);

    private async Task<ServiceReply<ReplayState, ReplayRefusal>> EnterFirstAsync(DateOnly day, CancellationToken cancellationToken)
    {
        if (days.Current is not null)
        {
            return Refused(ReplayRefusal.Started);
        }
        if (day >= State.LastDay)
        {
            return Refused(ReplayRefusal.NotInThePast);
        }
        if ((await companies.ListAsync(cancellationToken)).Count > 0)
        {
            return Refused(ReplayRefusal.CompaniesExist);
        }
        await days.EnterAsync(day, mornings.On(day), cancellationToken);
        return ServiceReply<ReplayState, ReplayRefusal>.Of(State);
    }

    private async Task<ServiceReply<ReplayState, ReplayRefusal>> MoveAsync(DateOnly day, CancellationToken cancellationToken)
    {
        if (days.Current is not { } current)
        {
            return Refused(ReplayRefusal.NotStarted);
        }
        if (day <= current.Day)
        {
            return Refused(ReplayRefusal.NotLater);
        }
        if (day > State.LastDay)
        {
            return Refused(ReplayRefusal.ReachedToday);
        }
        if ((await runs.LatestAsync(cancellationToken)).Any(run => run.State is ResearchRunning))
        {
            return Refused(ReplayRefusal.ResearchRunning);
        }
        var morning = mornings.On(day);
        await days.EnterAsync(day, morning, cancellationToken);
        await morningRun.StartDueAsync(morning, cancellationToken);
        return ServiceReply<ReplayState, ReplayRefusal>.Of(State);
    }

    private static ServiceReply<ReplayState, ReplayRefusal> Refused(ReplayRefusal refusal) =>
        ServiceReply<ReplayState, ReplayRefusal>.Of(refusal);

    public static string Explained(ReplayRefusal refusal) =>
        refusal switch
        {
            ReplayRefusal.Started => "The replay has already started: go on with next-day, or start the app with a fresh replay database.",
            ReplayRefusal.NotStarted => "The replay has not started yet: start it with the day it begins on.",
            ReplayRefusal.NotInThePast => "A replay begins on a day before today.",
            ReplayRefusal.CompaniesExist =>
                "The replay database already holds companies: start the app with a fresh replay database, then start the replay before adding a company.",
            ReplayRefusal.ResearchRunning => "A research is still running on this day: wait until it ends, then go to the next day.",
            ReplayRefusal.NotLater => "The replay only moves forward: choose a day after the one it is on.",
            ReplayRefusal.ReachedToday => "That day is after today: the replay reaches today at most.",
            _ => throw new UnreachableException($"The replay refusal {refusal} has no explanation: add it here."),
        };
}
