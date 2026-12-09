using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace LandedCost;

public sealed class SqlReceiptStore(string connectionString)
{
    public async Task<ImportResult> ImportAsync(Receipt receipt)
    {
        var calculated = CostAllocator.Calculate(receipt);
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Rate = receipt.AudPerEur!.Value.ToString("G29", CultureInfo.InvariantCulture),
            receipt.FreightAudCents,
            receipt.CustomsAudCents,
            Lines = receipt.Lines.OrderBy(line => line.LineNumber)
        }));

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);

        // Hold a key-range lock on the receipt ID until the new header and valuation rows commit.
        await using var lookup = ReceiptCommand(connection, transaction, receipt.ReceiptId,
            "SELECT Fingerprint FROM dbo.Receipts WITH (UPDLOCK, HOLDLOCK) WHERE ReceiptId = @receiptId;");
        var existing = (byte[]?)await lookup.ExecuteScalarAsync();
        if (existing is not null && !existing.AsSpan().SequenceEqual(fingerprint))
            throw new InvalidOperationException("This receipt ID was already imported with different data.");

        if (existing is null)
        {
            await using var header = ReceiptCommand(connection, transaction, receipt.ReceiptId,
                "INSERT INTO dbo.Receipts (ReceiptId, Fingerprint) VALUES (@receiptId, @fingerprint);");
            header.Parameters.Add("@fingerprint", SqlDbType.Binary, 32).Value = fingerprint;
            await header.ExecuteNonQueryAsync();

            foreach (var line in calculated)
                await InsertLineAsync(connection, transaction, receipt.ReceiptId, line);
        }

        var stored = await ReadLinesAsync(connection, transaction, receipt.ReceiptId);
        await transaction.CommitAsync();
        return new ImportResult(existing is null, stored);
    }

    private static async Task InsertLineAsync(SqlConnection connection, SqlTransaction transaction,
        string receiptId, ValuationLine line)
    {
        await using var insert = ReceiptCommand(connection, transaction, receiptId, """
            INSERT INTO dbo.InventoryValuations (
                ReceiptId, LineNumber, Sku, Quantity, PurchaseEurCents, PurchaseAudCents, FreightAudCents, CustomsAudCents
            ) VALUES (@receiptId, @lineNumber, @sku, @quantity, @eur, @aud, @freight, @customs);
            """);
        insert.Parameters.Add("@lineNumber", SqlDbType.Int).Value = line.LineNumber;
        insert.Parameters.Add("@sku", SqlDbType.NVarChar, 40).Value = line.Sku;
        insert.Parameters.Add("@quantity", SqlDbType.Int).Value = line.Quantity;
        insert.Parameters.Add("@eur", SqlDbType.BigInt).Value = line.PurchaseEurCents;
        insert.Parameters.Add("@aud", SqlDbType.BigInt).Value = line.PurchaseAudCents;
        insert.Parameters.Add("@freight", SqlDbType.BigInt).Value = line.FreightAudCents;
        insert.Parameters.Add("@customs", SqlDbType.BigInt).Value = line.CustomsAudCents;
        await insert.ExecuteNonQueryAsync();
    }

    private static async Task<ValuationLine[]> ReadLinesAsync(SqlConnection connection, SqlTransaction transaction,
        string receiptId)
    {
        await using var query = ReceiptCommand(connection, transaction, receiptId, """
            SELECT LineNumber, Sku, Quantity, PurchaseEurCents, PurchaseAudCents, FreightAudCents, CustomsAudCents
            FROM dbo.InventoryValuations WHERE ReceiptId = @receiptId ORDER BY LineNumber;
            """);
        await using var reader = await query.ExecuteReaderAsync();
        var lines = new List<ValuationLine>();
        while (await reader.ReadAsync())
        {
            lines.Add(new ValuationLine(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2),
                reader.GetInt64(3), reader.GetInt64(4), reader.GetInt64(5), reader.GetInt64(6)));
        }
        return lines.ToArray();
    }

    private static SqlCommand ReceiptCommand(SqlConnection connection, SqlTransaction transaction,
        string receiptId, string sql)
    {
        var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@receiptId", SqlDbType.NVarChar, 40).Value = receiptId;
        return command;
    }
}

public sealed record ImportResult(bool WasImported, ValuationLine[] Lines);
