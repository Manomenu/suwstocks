namespace Suwstocks.Twins.Tests.Tiingo;

public sealed class RealTiingoConformanceTests : TiingoConformance
{
    internal override TiingoTarget Target
    {
        get
        {
            if (RealTiingoTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealTiingoTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
