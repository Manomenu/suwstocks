namespace Suwstocks.Twins.Tests.Logos;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinLogoConformanceTests(TwinLogoTarget twin) : LogoConformance, IClassFixture<TwinLogoTarget>
{
    internal override LogoTarget Target => twin.Target;
}
