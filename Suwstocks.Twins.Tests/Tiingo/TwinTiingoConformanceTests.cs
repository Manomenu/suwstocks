namespace Suwstocks.Twins.Tests.Tiingo;

public sealed class TwinTiingoConformanceTests(TwinTiingoTarget twin) : TiingoConformance, IClassFixture<TwinTiingoTarget>
{
    internal override TiingoTarget Target => twin.Target;
}
