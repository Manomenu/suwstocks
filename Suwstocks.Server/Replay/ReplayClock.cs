namespace Suwstocks.Server.Replay;

internal sealed class ReplayClock(ReplayDays days, TimeSpan heldAfterMorning) : TimeProvider
{
    public override DateTimeOffset GetUtcNow()
    {
        var real = System.GetUtcNow();
        if (days.Current is not { } replayed)
        {
            return real;
        }
        var spent = real - replayed.EnteredAt;
        return replayed.Morning + (spent < heldAfterMorning ? spent : heldAfterMorning);
    }
}
