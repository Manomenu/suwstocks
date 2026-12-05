using System.Globalization;

namespace Suwstocks.Server.Research;

internal readonly record struct Cik(int Value)
{
    public string Padded => Value.ToString("D10", CultureInfo.InvariantCulture);
}
