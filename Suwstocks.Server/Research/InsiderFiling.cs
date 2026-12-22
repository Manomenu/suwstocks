using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal sealed record InsiderFiling(
    string Insider,
    InsiderRole Role,
    string? OfficerTitle,
    bool Planned,
    IReadOnlyList<InsiderTransaction> Transactions
)
{
    private const string Purchase = "P";
    private const string Sale = "S";

    public static InsiderFiling? Parse(string xml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException)
        {
            return null;
        }
        var root = document.Root;
        var owner = root?.Element("reportingOwner");
        if (root is null || owner?.Element("reportingOwnerId")?.Element("rptOwnerName")?.Value.Trim() is not { Length: > 0 } insider)
        {
            return null;
        }
        var relationship = owner.Element("reportingOwnerRelationship");
        return new InsiderFiling(
            insider,
            RoleOf(relationship),
            relationship?.Element("officerTitle")?.Value.Trim() is { Length: > 0 } title ? title : null,
            IsSet(root.Element("aff10b5One")),
            [
                .. (root.Element("nonDerivativeTable")?.Elements("nonDerivativeTransaction") ?? [])
                    .Select(Transaction)
                    .OfType<InsiderTransaction>(),
            ]
        );
    }

    public IReadOnlyList<InsiderTransactionSum> Opportunistic() =>
        Planned
            ? []
            :
            [
                .. Transactions
                    .Where(transaction => transaction.Code is Purchase or Sale)
                    .GroupBy(transaction => transaction.Code == Purchase ? TradeDirection.Buy : TradeDirection.Sell)
                    .Select(group => InsiderTransactionSum.Of(group.Key, [.. group])),
            ];

    public Evidence ExplanationOf(InsiderTransactionSum trade)
    {
        var who = OfficerTitle is { } title ? $"{Insider} ({title})" : Insider;
        var did = trade.Direction == TradeDirection.Buy ? "bought" : "sold";
        var shares = trade.Shares.ToString("#,0.####", CultureInfo.InvariantCulture);
        var price = trade.Price is { } each ? $" at an average of ${each.ToString("0.00##", CultureInfo.InvariantCulture)} a share" : "";
        return new Evidence(
            EvidenceKind.Explanation,
            $"Table of non-derivative transactions: {who} {did} {shares} shares on {trade.TradedOn:yyyy-MM-dd}{price}."
        );
    }

    private static InsiderRole RoleOf(XElement? relationship) =>
        IsSet(relationship?.Element("isOfficer")) ? InsiderRole.Officer
        : IsSet(relationship?.Element("isDirector")) ? InsiderRole.Director
        : IsSet(relationship?.Element("isTenPercentOwner")) ? InsiderRole.TenPercentOwner
        : InsiderRole.Other;

    private static bool IsSet(XElement? flag) => flag?.Value.Trim() is "1" or "true";

    private static InsiderTransaction? Transaction(XElement row)
    {
        var amounts = row.Element("transactionAmounts");
        var code = row.Element("transactionCoding")?.Element("transactionCode")?.Value.Trim();
        var day = ValueOf(row.Element("transactionDate"));
        var shares = Number(ValueOf(amounts?.Element("transactionShares")));
        if (
            code is not { Length: > 0 }
            || !DateOnly.TryParse(day?[..Math.Min(day.Length, 10)], CultureInfo.InvariantCulture, out var tradedOn)
            || shares is not > 0
        )
        {
            return null;
        }
        return new InsiderTransaction(
            code,
            tradedOn,
            shares.Value,
            Number(ValueOf(amounts?.Element("transactionPricePerShare"))) is > 0 and var price ? price : null
        );
    }

    private static string? ValueOf(XElement? field) => field?.Element("value")?.Value.Trim();

    private static decimal? Number(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;
}
