using Microsoft.Data.SqlClient;

namespace LandedCost.Tests;

public sealed class SqlReceiptTests : IAsyncLifetime
{
    private readonly string database = "LandedCostTest_" + Guid.NewGuid().ToString("N");
    private string ConnectionString => LabDatabase.ConnectionString(database);

    public Task InitializeAsync() => LabDatabase.InitializeAsync(database);

    [Fact]
    public async Task ReplaysTheReceiptWithoutChangingValuation()
    {
        var receipt = Fixture.Read();
        var first = await new SqlReceiptStore(ConnectionString).ImportAsync(receipt);
        var replay = await new SqlReceiptStore(ConnectionString).ImportAsync(receipt);

        Assert.True(first.WasImported);
        Assert.False(replay.WasImported);
        Assert.Equal(first.Lines, replay.Lines);
        Assert.Equal((1, 3, 27903L), await ReadLedger());
    }

    [Fact]
    public async Task RejectsMissingExchangeRateBeforeWriting()
    {
        var receipt = Fixture.Read() with { AudPerEur = null };
        var store = new SqlReceiptStore(ConnectionString);

        await Assert.ThrowsAsync<ArgumentException>(() => store.ImportAsync(receipt));
        Assert.Equal((0, 0, 0L), await ReadLedger());
    }

    [Fact]
    public async Task RejectsAChangedReceiptWithTheSameId()
    {
        var receipt = Fixture.Read();
        var store = new SqlReceiptStore(ConnectionString);
        await store.ImportAsync(receipt);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ImportAsync(receipt with { FreightAudCents = receipt.FreightAudCents + 1 }));
        Assert.Equal((1, 3, 27903L), await ReadLedger());
    }

    [Fact]
    public async Task ConcurrentImportsCommitTheReceiptOnce()
    {
        var receipt = Fixture.Read();
        var first = new SqlReceiptStore(ConnectionString).ImportAsync(receipt);
        var second = new SqlReceiptStore(ConnectionString).ImportAsync(receipt);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, result => result.WasImported);
        Assert.Equal((1, 3, 27903L), await ReadLedger());
    }

    private async Task<(int Receipts, int Lines, long LandedCents)> ReadLedger()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var query = new SqlCommand("""
            SELECT (SELECT COUNT(*) FROM dbo.Receipts), COUNT(*), COALESCE(SUM(LandedAudCents), 0)
            FROM dbo.InventoryValuations;
            """, connection);
        await using var reader = await query.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt64(2));
    }

    public async Task DisposeAsync()
    {
        await using var connection = new SqlConnection(LabDatabase.ConnectionString("master"));
        await connection.OpenAsync();
        await using var drop = new SqlCommand($"DROP DATABASE IF EXISTS [{database}];", connection);
        await drop.ExecuteNonQueryAsync();
    }
}
