using System.Globalization;
using System.Text;

namespace LandedCost;

internal static class ReconciliationCsv
{
    internal static string Format(Receipt receipt, ValuationLine[] lines)
    {
        var csv = new StringBuilder(
            "receipt_id,line_number,sku,quantity,purchase_eur,aud_per_eur,purchase_aud,freight_aud,customs_aud,landed_aud\n");
        var rate = receipt.AudPerEur!.Value.ToString("G29", CultureInfo.InvariantCulture);
        foreach (var line in lines)
        {
            csv.Append(FormattableString.Invariant(
                $"{receipt.ReceiptId},{line.LineNumber},{line.Sku},{line.Quantity},{Money(line.PurchaseEurCents)},{rate},"));
            csv.Append($"{Money(line.PurchaseAudCents)},{Money(line.FreightAudCents)},{Money(line.CustomsAudCents)},{Money(line.LandedAudCents)}\n");
        }

        csv.Append($"{receipt.ReceiptId},TOTAL,,,{Money(lines.Sum(line => line.PurchaseEurCents))},{rate},");
        csv.Append($"{Money(lines.Sum(line => line.PurchaseAudCents))},{Money(lines.Sum(line => line.FreightAudCents))},");
        csv.Append($"{Money(lines.Sum(line => line.CustomsAudCents))},{Money(lines.Sum(line => line.LandedAudCents))}\n");
        return csv.ToString();
    }

    private static string Money(long cents) => (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
}
