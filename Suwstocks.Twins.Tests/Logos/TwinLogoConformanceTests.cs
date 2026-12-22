namespace Suwstocks.Twins.Tests.Logos;

public sealed class TwinLogoConformanceTests(TwinLogoTarget twin) : LogoConformance, IClassFixture<TwinLogoTarget>
{
    internal override LogoTarget Target => twin.Target;
}
