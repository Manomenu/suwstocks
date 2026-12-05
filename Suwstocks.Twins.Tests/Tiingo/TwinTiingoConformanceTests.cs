namespace Suwstocks.Twins.Tests.Tiingo;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinTiingoConformanceTests(TwinTiingoTarget twin) : TiingoConformance, IClassFixture<TwinTiingoTarget>
{
    internal override TiingoTarget Target => twin.Target;
}
