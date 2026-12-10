using Suwstocks.Ontology.Knowledge;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class InsiderFilingTests
{
    private static string Filing(
        string planned,
        string transactions,
        string relationship = "<isOfficer>true</isOfficer><officerTitle>Chief Financial Officer</officerTitle>"
    ) => $"""
        <?xml version="1.0"?>
        <ownershipDocument>
            <schemaVersion>X0609</schemaVersion>
            <documentType>4</documentType>
            <reportingOwner>
                <reportingOwnerId><rptOwnerName>Doe Jane</rptOwnerName></reportingOwnerId>
                <reportingOwnerRelationship>{relationship}</reportingOwnerRelationship>
            </reportingOwner>
            <aff10b5One>{planned}</aff10b5One>
            <nonDerivativeTable>{transactions}</nonDerivativeTable>
        </ownershipDocument>
        """;

    private static string Transaction(string code, string day, string shares, string? price) => $"""
        <nonDerivativeTransaction>
            <transactionDate><value>{day}</value></transactionDate>
            <transactionCoding><transactionFormType>4</transactionFormType><transactionCode>{code}</transactionCode></transactionCoding>
            <transactionAmounts>
                <transactionShares><value>{shares}</value></transactionShares>
                <transactionPricePerShare>{(price is null ? "" : $"<value>{price}</value>")}</transactionPricePerShare>
            </transactionAmounts>
        </nonDerivativeTransaction>
        """;

    [Fact]
    public void Sales_on_the_market_outside_a_plan_add_up_to_one_trade_at_their_average_price()
    {
        var filing = InsiderFiling.Parse(
            Filing(
                "false",
                Transaction("S", "2026-12-02", "1000", "10")
                    + Transaction("S", "2026-12-01", "3000", "20")
                    + Transaction("F", "2026-12-01", "500", "20")
            )
        );

        Assert.NotNull(filing);
        Assert.Equal(("Doe Jane", InsiderRole.Officer, "Chief Financial Officer"), (filing.Insider, filing.Role, filing.OfficerTitle));
        var trade = Assert.Single(filing.Opportunistic());
        Assert.Equal(new InsiderTransactionSum(TradeDirection.Sell, new DateOnly(2026, 12, 1), 4000, 17.5m), trade);
    }

    [Fact]
    public void A_filing_made_under_a_trading_plan_has_no_opportunistic_trade()
    {
        var filing = InsiderFiling.Parse(Filing("true", Transaction("S", "2026-12-01", "2398", "350.93")));

        Assert.NotNull(filing);
        Assert.Empty(filing.Opportunistic());
    }

    [Fact]
    public void Grants_exercises_and_gifts_are_not_trades_and_a_purchase_without_a_price_keeps_no_price()
    {
        var filing = InsiderFiling.Parse(
            Filing(
                "0",
                Transaction("A", "2026-12-01", "100", null)
                    + Transaction("M", "2026-12-01", "100", "5")
                    + Transaction("G", "2026-12-01", "50", null)
                    + Transaction("P", "2026-12-03", "200", null),
                "<isDirector>1</isDirector>"
            )
        );

        Assert.NotNull(filing);
        Assert.Equal(InsiderRole.Director, filing.Role);
        Assert.Equal([new InsiderTransactionSum(TradeDirection.Buy, new DateOnly(2026, 12, 3), 200, null)], filing.Opportunistic());
    }

    [Fact]
    public void A_document_that_is_not_an_ownership_filing_is_not_read()
    {
        Assert.Null(InsiderFiling.Parse("<html><body>FORM 4</body></html>"));
        Assert.Null(InsiderFiling.Parse("not xml"));
    }
}
