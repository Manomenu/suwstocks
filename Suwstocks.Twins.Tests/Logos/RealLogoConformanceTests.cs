namespace Suwstocks.Twins.Tests.Logos;

public sealed class RealLogoConformanceTests : LogoConformance
{
    internal override LogoTarget Target
    {
        get
        {
            if (RealLogoTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealLogoTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
