using Suwstocks.Server.Logos;

namespace Suwstocks.Server.Tests.Logos;

public sealed class RecentLogosTests
{
    [Fact]
    public void It_keeps_the_most_recently_used_logos_and_forgets_the_least_recently_used_one_beyond_the_limit()
    {
        var recent = new RecentLogos();
        for (var index = 0; index < RecentLogos.Kept; index++)
        {
            recent.Keep($"T{index}", [(byte)index]);
        }

        Assert.True(recent.TryGet("T0", out _));
        recent.Keep("NEW", null);

        Assert.True(recent.TryGet("T0", out var first));
        Assert.Equal([0], first);
        Assert.False(recent.TryGet("T1", out _));
        Assert.True(recent.TryGet("NEW", out var missing));
        Assert.Null(missing);
    }
}
