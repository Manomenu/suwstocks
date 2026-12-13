namespace Suwstocks.Server.Replay;

internal sealed class ReplayClock(ReplayDays days) : TimeProvider
{
    private static readonly TimeSpan BeforeMidnight = new(17, 59, 59);

    public override DateTimeOffset GetUtcNow()
    {
        var real = System.GetUtcNow();
        if (days.Current is not { } replayed)
        {
            return real;
        }
        var spent = real - replayed.EnteredAt;
        return replayed.Morning + (spent < BeforeMidnight ? spent : BeforeMidnight);
    }
}
