using System;
using Voyage.Core;
using Xunit;

namespace Voyage.Tests;

public class MarketTests
{
    // Independently evaluated, not regenerated from the production quote function.
    [Theory]
    [InlineData(0, 200, 180)]
    [InlineData(1, 166, 149)]
    [InlineData(2, 127, 114)]
    [InlineData(3, 107, 96)]
    [InlineData(4, 94, 84)]
    [InlineData(5, 85, 76)]
    [InlineData(24, 40, 36)]
    [InlineData(25, 40, 36)]
    public void IntegratedUnitMatchesHandLedger(int low, int ask, int bid)
    {
        Assert.Equal(ask, MarketRules.Unit(100, 1000, 4, low, true));
        Assert.Equal(bid, MarketRules.Unit(100, 1000, 4, low, false));
    }

    [Fact]
    public void FractionalClampBoundariesAreIntegratedRatherThanMidpointSampled()
    {
        // T=2: upper clamp ends at stock 0.5; lower clamp starts at 12.5.
        Assert.Equal(183, MarketRules.Unit(100, 1000, 2, 0, true));
        // Raise the unit value to make that half-interval's curvature visible.
        // Integral [12,12.5]+[12.5,13] = 2*sqrt(2)*(sqrt(12.5)-sqrt(12)) + .2
        Assert.Equal(4020, MarketRules.Unit(10000, 1000, 2, 12, true));
    }

    [Fact]
    public void ExactlyHalfCentOnFlatTailRoundsUpWithoutCancellation()
    {
        // B=125, M=.65 and the lower clamp .4 => 32.5 cents exactly,
        // regardless of how far out the stock interval is.
        foreach (int stock in new[] { 25, 26, 27, 35, 301 })
        {
            Assert.Equal(33, MarketRules.Unit(125, 650, 4, stock, true));
            Assert.Equal(29, MarketRules.Unit(125, 650, 4, stock, false));
        }
    }

    [Fact]
    public void SplitOrderMatchesIndependentPrefixLedgerFor100000Partitions()
    {
        var rng = new Random(1625);
        const int target = 32;
        const int basePrice = 443;
        const int factor = 1250;
        var total = new long[321];
        var sale = new long[321];
        for (int high = 1; high < total.Length; ++high)
        {
            int ask = MarketRules.Unit(basePrice, factor, target, high - 1, true);
            int bid = MarketRules.Unit(basePrice, factor, target, high - 1, false);
            Assert.InRange(bid, 0, ask - 1);
            total[high] = total[high - 1] + ask;
            sale[high] = sale[high - 1] + bid;
        }
        for (int n = 0; n < 100_000; ++n)
        {
            int high = rng.Next(2, total.Length);
            int count = rng.Next(2, Math.Min(high, 25) + 1);
            int remaining = count, cursor = high;
            long cost = 0, proceeds = 0;
            while (remaining != 0)
            {
                int part = rng.Next(1, remaining + 1);
                for (int i = 0; i < part; i++)
                {
                    --cursor;
                    cost += MarketRules.Unit(basePrice, factor, target, cursor, true);
                    proceeds += MarketRules.Unit(basePrice, factor, target, cursor, false);
                }
                remaining -= part;
            }
            Assert.Equal(total[high] - total[high - count], cost);
            Assert.Equal(sale[high] - sale[high - count], proceeds);
            Assert.True(cost > proceeds);
        }
    }
}
