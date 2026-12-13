using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed class MorningClock(IOptions<MorningRunOptions> options, TimeProvider clock)
{
    private readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateTimeOffset Last(DateTimeOffset now)
    {
        var today = Day(now);
        var morning = On(today);
        return morning <= now ? morning : On(today.AddDays(-1));
    }

    public DateTimeOffset Next(DateTimeOffset now) => On(Day(Last(now)).AddDays(1));

    public DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);

    public DateTimeOffset On(DateOnly day)
    {
        var local = day.ToDateTime(options.Value.Time);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
