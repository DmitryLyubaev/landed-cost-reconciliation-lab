using System.Data;
using Microsoft.Data.SqlClient;

namespace LandedCost;

public static class LabDatabase
{
    public const string DemoName = "LandedCostLab";

    public static string ConnectionString(string database) => new SqlConnectionStringBuilder
    {
        DataSource = @"lpc:.\SQLEXPRESS",
        InitialCatalog = database,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
        Pooling = false,
        ConnectTimeout = 5
    }.ConnectionString;

    public static async Task InitializeAsync(string database)
    {
        await using (var master = new SqlConnection(ConnectionString("master")))
        {
            await master.OpenAsync();
            await using var create = new SqlCommand("""
                DECLARE @create nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(@name);
                IF DB_ID(@name) IS NULL EXEC sys.sp_executesql @create;
                """, master);
            create.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
            await create.ExecuteNonQueryAsync();
        }

        await using var connection = new SqlConnection(ConnectionString(database));
        await connection.OpenAsync();
        await using var schema = new SqlCommand(Schema, connection);
        await schema.ExecuteNonQueryAsync();
    }

    private const string Schema = """
        IF OBJECT_ID(N'dbo.Receipts', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Receipts (
                ReceiptId nvarchar(40) NOT NULL PRIMARY KEY,
                Fingerprint binary(32) NOT NULL
            );
        END;

        IF OBJECT_ID(N'dbo.InventoryValuations', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.InventoryValuations (
                ReceiptId nvarchar(40) NOT NULL REFERENCES dbo.Receipts(ReceiptId),
                LineNumber int NOT NULL,
                Sku nvarchar(40) NOT NULL,
                Quantity int NOT NULL,
                PurchaseEurCents bigint NOT NULL,
                PurchaseAudCents bigint NOT NULL,
                FreightAudCents bigint NOT NULL,
                CustomsAudCents bigint NOT NULL,
                LandedAudCents AS (PurchaseAudCents + FreightAudCents + CustomsAudCents) PERSISTED,
                PRIMARY KEY (ReceiptId, LineNumber)
            );
        END;
        """;
}
