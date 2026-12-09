using System.Text.Json;

namespace LandedCost;

public sealed record Receipt(string ReceiptId, decimal? AudPerEur, long FreightAudCents, long CustomsAudCents, ReceiptLine[] Lines)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static Receipt Parse(string json) =>
        JsonSerializer.Deserialize<Receipt>(json, Options) ?? throw new ArgumentException("A receipt is required.");
}

public sealed record ReceiptLine(int LineNumber, string Sku, int Quantity, long UnitEurCents);

public sealed record ValuationLine(int LineNumber, string Sku, int Quantity, long PurchaseEurCents,
    long PurchaseAudCents, long FreightAudCents, long CustomsAudCents)
{
    public long LandedAudCents => checked(PurchaseAudCents + FreightAudCents + CustomsAudCents);
}
