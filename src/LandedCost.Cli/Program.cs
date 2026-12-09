using System.Globalization;
using System.Text.Json;
using LandedCost;
using Microsoft.Data.SqlClient;

try
{
    if (args is ["init"])
    {
        await LabDatabase.InitializeAsync(LabDatabase.DemoName);
        Console.WriteLine("SQL Server database LandedCostLab is ready.");
        return 0;
    }

    if (args is ["import", var receiptPath, var csvPath])
    {
        var receipt = Receipt.Parse(await File.ReadAllTextAsync(receiptPath));
        var store = new SqlReceiptStore(LabDatabase.ConnectionString(LabDatabase.DemoName));
        var result = await store.ImportAsync(receipt);
        await File.WriteAllTextAsync(csvPath, ReconciliationCsv.Format(receipt, result.Lines));

        var status = result.WasImported ? "IMPORTED" : "ALREADY IMPORTED";
        var total = (result.Lines.Sum(line => line.LandedAudCents) / 100m).ToString("0.00", CultureInfo.InvariantCulture);
        Console.WriteLine($"{status} {receipt.ReceiptId} | {result.Lines.Length} lines | AUD {total} | {csvPath}");
        return 0;
    }

    Console.Error.WriteLine("Usage: init | import <receipt.json> <reconciliation.csv>");
    return 2;
}
catch (SqlException error)
{
    Console.Error.WriteLine($"SQL Server operation failed (error {error.Number}). Verify the local SQLEXPRESS instance, permissions and init step.");
    return 1;
}
catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException
                              or JsonException or OverflowException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
