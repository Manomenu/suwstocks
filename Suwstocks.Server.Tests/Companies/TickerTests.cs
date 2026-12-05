using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Tests.Companies;

public sealed class TickerTests
{
    [Theory]
    [InlineData("AAPL", "AAPL")]
    [InlineData(" msft ", "MSFT")]
    [InlineData("BRK.B", "BRK.B")]
    [InlineData("F", "F")]
    public void A_us_ticker_is_read_in_capitals(string text, string ticker) => Assert.Equal(ticker, Ticker.Parse(text)?.Value);

    [Theory]
    [InlineData("")]
    [InlineData("TOOLONG")]
    [InlineData("AA PL")]
    [InlineData("7203")]
    [InlineData("VOW3.DE")]
    public void Anything_else_is_not_a_ticker(string text) => Assert.Null(Ticker.Parse(text));
}
