namespace Suwstocks.Twins.Tests.Sec;

internal sealed record SecTarget(Uri BaseAddress, Uri DataAddress, string UserAgent, string Ticker, int Cik)
{
    public string PaddedCik => Cik.ToString("D10", System.Globalization.CultureInfo.InvariantCulture);
}
