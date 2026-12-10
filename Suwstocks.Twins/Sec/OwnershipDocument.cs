using System.Globalization;
using System.Xml.Linq;

namespace Suwstocks.Twins.Sec;

internal static class OwnershipDocument
{
    public static string Of(TwinInsiderFiling filing)
    {
        var document = new XDocument(
            new XDeclaration("1.0", null, null),
            new XElement(
                "ownershipDocument",
                new XElement("schemaVersion", "X0609"),
                new XElement("documentType", "4"),
                new XElement("periodOfReport", Day(filing.Transactions.Min(transaction => transaction.Date))),
                new XElement("issuer", new XElement("issuerCik", filing.Cik.ToString("D10", CultureInfo.InvariantCulture))),
                new XElement(
                    "reportingOwner",
                    new XElement("reportingOwnerId", new XElement("rptOwnerName", filing.Insider)),
                    new XElement(
                        "reportingOwnerRelationship",
                        new XElement("isDirector", Flag(filing.IsDirector)),
                        new XElement("isOfficer", Flag(filing.OfficerTitle is not null)),
                        new XElement("isTenPercentOwner", "false"),
                        new XElement("isOther", "false"),
                        filing.OfficerTitle is { } title ? new XElement("officerTitle", title) : null
                    )
                ),
                new XElement("aff10b5One", Flag(filing.Planned)),
                new XElement("nonDerivativeTable", filing.Transactions.Select(Transaction))
            )
        );
        return $"{document.Declaration}\n{document.Root}";
    }

    private static XElement Transaction(TwinInsiderTransaction transaction) =>
        new(
            "nonDerivativeTransaction",
            new XElement("securityTitle", new XElement("value", "Common Stock")),
            new XElement("transactionDate", new XElement("value", Day(transaction.Date))),
            new XElement(
                "transactionCoding",
                new XElement("transactionFormType", "4"),
                new XElement("transactionCode", transaction.Code),
                new XElement("equitySwapInvolved", "false")
            ),
            new XElement(
                "transactionAmounts",
                new XElement("transactionShares", new XElement("value", transaction.Shares.ToString(CultureInfo.InvariantCulture))),
                new XElement(
                    "transactionPricePerShare",
                    transaction.Price is { } price ? new XElement("value", price.ToString(CultureInfo.InvariantCulture)) : null
                ),
                new XElement("transactionAcquiredDisposedCode", new XElement("value", transaction.Code == "P" ? "A" : "D"))
            )
        );

    private static string Flag(bool set) => set ? "true" : "false";

    internal static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
