using LandedCost;

namespace LandedCost.Tests;

public sealed class AllocationTests
{
    [Fact]
    public void ConvertsAndAllocatesEachChargeToTheCent()
    {
        var lines = CostAllocator.Calculate(Fixture.Read());

        Assert.Equal([6600L, 6600L, 13200L], lines.Select(line => line.PurchaseAudCents));
        Assert.Equal([250L, 250L, 501L], lines.Select(line => line.FreightAudCents));
        Assert.Equal([126L, 125L, 251L], lines.Select(line => line.CustomsAudCents));
        Assert.Equal([6976L, 6975L, 13952L], lines.Select(line => line.LandedAudCents));
        Assert.Equal(1001, lines.Sum(line => line.FreightAudCents));
        Assert.Equal(502, lines.Sum(line => line.CustomsAudCents));
        Assert.Equal(27903, lines.Sum(line => line.LandedAudCents));
    }

    [Fact]
    public void UsesLineNumberToBreakARoundingTieEvenWhenInputOrderChanges()
    {
        var receipt = Fixture.Read();
        var lines = CostAllocator.Calculate(receipt with { Lines = [.. receipt.Lines.Reverse()] });

        Assert.Equal([1, 2, 3], lines.Select(line => line.LineNumber));
        Assert.Equal(126, lines[0].CustomsAudCents);
        Assert.Equal(125, lines[1].CustomsAudCents);
    }

    [Fact]
    public void RejectsAnAbsentOrZeroExchangeRate()
    {
        var receipt = Fixture.Read();
        Assert.Throws<ArgumentException>(() => CostAllocator.Calculate(receipt with { AudPerEur = null }));
        Assert.Throws<ArgumentException>(() => CostAllocator.Calculate(receipt with { AudPerEur = 0 }));
    }
}

internal static class Fixture
{
    internal static Receipt Read() => Receipt.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "receipt.json")));
}
