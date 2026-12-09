using System.Numerics;
using System.Text.RegularExpressions;

namespace LandedCost;

public static class CostAllocator
{
    public static ValuationLine[] Calculate(Receipt receipt)
    {
        if (receipt.AudPerEur is not > 0m)
            throw new ArgumentException("A positive AUD-per-EUR exchange rate is required.");
        if (!IsIdentifier(receipt.ReceiptId) || receipt.FreightAudCents < 0 || receipt.CustomsAudCents < 0)
            throw new ArgumentException("The receipt needs a valid ID and nonnegative charges.");
        if (receipt.Lines is not { Length: > 0 } ||
            receipt.Lines.Any(line => line is null || line.LineNumber <= 0 || !IsIdentifier(line.Sku) ||
                line.Quantity <= 0 || line.UnitEurCents <= 0) ||
            receipt.Lines.Select(line => line.LineNumber).Distinct().Count() != receipt.Lines.Length)
            throw new ArgumentException("Use distinct positive line numbers, valid SKUs and positive quantities and unit costs.");

        var lines = receipt.Lines.OrderBy(line => line.LineNumber).ToArray();
        var euros = lines.Select(line => checked(line.UnitEurCents * line.Quantity)).ToArray();
        // Check the invoice total before the receipt can be written to the ledger.
        _ = euros.Sum();
        var aud = euros.Select(cents => (long)decimal.Round(cents * receipt.AudPerEur.Value, 0,
            MidpointRounding.AwayFromZero)).ToArray();
        var totalValue = aud.Sum();
        if (totalValue == 0)
            throw new ArgumentException("The converted receipt value needs to be at least one AUD cent.");

        checked { _ = totalValue + receipt.FreightAudCents + receipt.CustomsAudCents; }
        var freight = Allocate(receipt.FreightAudCents, aud, totalValue);
        var customs = Allocate(receipt.CustomsAudCents, aud, totalValue);
        return lines.Select((line, index) => new ValuationLine(line.LineNumber, line.Sku, line.Quantity,
            euros[index], aud[index], freight[index], customs[index])).ToArray();
    }

    private static long[] Allocate(long charge, long[] weights, long sumOfWeights)
    {
        var shares = new long[weights.Length];
        var remainders = new BigInteger[weights.Length];
        var unallocated = charge;
        for (var index = 0; index < weights.Length; index++)
        {
            shares[index] = (long)BigInteger.DivRem((BigInteger)charge * weights[index], sumOfWeights,
                out remainders[index]);
            unallocated -= shares[index];
        }

        // The source is already in line-number order, so equal remainders go to earlier lines.
        foreach (var index in Enumerable.Range(0, weights.Length)
                     .OrderByDescending(index => remainders[index]).ThenBy(index => index).Take((int)unallocated))
            shares[index]++;
        return shares;
    }

    private static bool IsIdentifier(string? value) =>
        value is not null && Regex.IsMatch(value, @"\A[A-Z0-9][A-Z0-9-]{0,39}\z", RegexOptions.CultureInvariant);
}
