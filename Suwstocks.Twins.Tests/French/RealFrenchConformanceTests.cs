namespace Suwstocks.Twins.Tests.French;

public sealed class RealFrenchConformanceTests : FrenchConformance
{
    internal override FrenchTarget Target
    {
        get
        {
            if (RealFrenchTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealFrenchTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
