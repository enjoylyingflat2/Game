using System;
using System.Linq;
using System.Collections.Generic;
using Voyage.Core;
using Voyage.Data;
using Xunit;

namespace Voyage.Tests;

public class WorldTests
{
    const string Player = "player", Port = "yuegang", Good = "silk";
    static World Fresh() => new(Catalog.Parse(WorldResources.DefaultJson()), 1625);
    static Outcome Buy(World w, int count = 1, int version = -1, string actor = Player) =>
        w.Apply(new Order(actor, "buy", Good, count, version));
    static Outcome Sell(World w, int count = 1) => w.Apply(new Order(Player, "sell", Good, count));
    static int Stock(World w) => w.ReadLiveStock(Player, Port, Good);
    static int Cargo(World w) => w.Observe(Player).Cargo.GetValueOrDefault(Good);
    static void TradeRoom(World w)
    {
        w.State.Ships[Player].Cash = 1_000_000;
        w.State.Ships[Player].Capacity = 200;
    }

    [Fact]
    public void BulkAndPartialOrdersSettleIdenticallyThroughCommandGateway()
    {
        var a = Fresh(); var b = Fresh(); TradeRoom(a); TradeRoom(b);
        var one = Buy(a, 3); var two = Buy(b, 2); var last = Buy(b);
        Assert.True(one.Ok && two.Ok && last.Ok);
        Assert.Equal(3, one.Units); Assert.Equal(2, two.Units); Assert.Equal(1, last.Units);
        Assert.Equal(one.Cents, two.Cents + last.Cents);
        Assert.Equal(a.Observe(Player).Cash, b.Observe(Player).Cash);
        Assert.Equal(Cargo(a), Cargo(b)); Assert.Equal(Stock(a), Stock(b));
        var wholeSale = Sell(a, 3); var firstSale = Sell(b, 1); var restSale = Sell(b, 2);
        Assert.True(wholeSale.Ok && firstSale.Ok && restSale.Ok);
        Assert.Equal(3, wholeSale.Units); Assert.Equal(wholeSale.Cents, firstSale.Cents + restSale.Cents);
        Assert.True(one.Cents > wholeSale.Cents);
        Assert.Equal(a.Observe(Player).Cash, b.Observe(Player).Cash);
    }

    [Fact]
    public void ImmediateRoundTripRestoresGoodsButCannotMintCash()
    {
        var w = Fresh(); long cash = w.Observe(Player).Cash;
        int stock = Stock(w), cargo = Cargo(w);
        var bought = Buy(w); var sold = Sell(w);
        Assert.True(bought.Ok && sold.Ok);
        Assert.Equal(stock, Stock(w)); Assert.Equal(cargo, Cargo(w));
        Assert.True(cash > w.Observe(Player).Cash);
        Assert.Equal(cash - bought.Cents + sold.Cents, w.Observe(Player).Cash);
    }

    [Fact]
    public void ExactChangeAcceptedOneCentShortRejectedWithoutMutation()
    {
        var reference = Fresh(); var price = Buy(reference);
        Assert.True(price.Ok); Assert.True(price.Cents > 0);
        var exact = Fresh(); exact.State.Ships[Player].Cash = price.Cents;
        Assert.True(Buy(exact).Ok); Assert.Equal(0L, exact.Observe(Player).Cash);
        var shortByOne = Fresh(); shortByOne.State.Ships[Player].Cash = price.Cents - 1;
        int before = Stock(shortByOne), cargo = Cargo(shortByOne), version = shortByOne.MarketVersion(Player);
        Assert.False(Buy(shortByOne).Ok);
        Assert.Equal(price.Cents - 1, shortByOne.Observe(Player).Cash);
        Assert.Equal(before, Stock(shortByOne)); Assert.Equal(cargo, Cargo(shortByOne));
        Assert.Equal(version, shortByOne.MarketVersion(Player));
    }

    [Fact]
    public void FullHoldAndEmptyStockDoNotCharge()
    {
        var w = Fresh(); w.State.Ships[Player].Capacity = w.Observe(Player).Cargo.Values.Sum();
        int stock = Stock(w); long cash = w.Observe(Player).Cash;
        Assert.False(Buy(w).Ok); Assert.Equal(stock, Stock(w)); Assert.Equal(cash, w.Observe(Player).Cash);
        var empty = Fresh(); TradeRoom(empty); empty.State.Markets[Port].Stock[Good] = 1;
        var last = Buy(empty); Assert.True(last.Ok); Assert.Equal(1, last.Units);
        long paid = empty.Observe(Player).Cash; int carried = Cargo(empty);
        Assert.False(Buy(empty).Ok); Assert.Equal(0, Stock(empty));
        Assert.Equal(paid, empty.Observe(Player).Cash); Assert.Equal(carried, Cargo(empty));
    }

    [Fact]
    public void StaleMarketVersionIsRejectedEvenWhenMoreStockRemains()
    {
        var w = Fresh(); TradeRoom(w); int version = w.MarketVersion(Player);
        Assert.True(Buy(w, version:version).Ok); Assert.NotEqual(version, w.MarketVersion(Player));
        int stock = Stock(w), held = Cargo(w); long cash = w.Observe(Player).Cash;
        Assert.False(Buy(w, version:version).Ok);
        Assert.Equal(stock, Stock(w)); Assert.Equal(held, Cargo(w)); Assert.Equal(cash, w.Observe(Player).Cash);
        Assert.True(Buy(w, version:w.MarketVersion(Player)).Ok);
    }

    [Fact]
    public void PublicQuotaIsPositiveFiniteIndependentAndResetsOnlyAfterWindow()
    {
        var w = Fresh(); TradeRoom(w); w.State.Markets[Port].Stock[Good] = 200;
        int bought = 0;
        while (bought < 200 && Buy(w).Ok) bought++;
        Assert.InRange(bought, 1, 199); Assert.True(Stock(w) > 0);
        string rival = w.Actors.First(id => id != Player);
        w.State.Ships[rival].Port = Port; w.State.Ships[rival].Cash = 1_000_000;
        w.State.Ships[rival].Capacity = 200;
        Assert.True(Buy(w, actor:rival).Ok);
        Assert.False(Buy(w).Ok);
        for (int i = 0; i < 5; ++i) w.Apply(new Order(Player, "tick"));
        Assert.True(Buy(w).Ok);
    }

    [Fact]
    public void EveryHallLevelRaisesOnlyItsOwnersWindowAndLevelFourIsRefused()
    {
        var w = Fresh(); TradeRoom(w);
        int target = Catalog.Parse(WorldResources.DefaultJson()).Goods.Single(x => x.Id == Good).TargetStock;
        w.State.Markets[Port].Stock[Good] = 200;
        int spent = 0;
        for (int level = 0; level <= 3; level++)
        {
            if (level != 0) Assert.True(w.Apply(new Order(Player,"build")).Ok);
            int cap = Math.Max(1, target * (12 + 6 * level) / 100);
            var buy = Buy(w, cap - spent); Assert.True(buy.Ok); Assert.Equal(cap - spent, buy.Units);
            Assert.False(Buy(w).Ok); spent = cap;
        }
        long before = w.Observe(Player).Cash;
        Assert.False(w.Apply(new Order(Player,"build")).Ok);
        Assert.Equal(before, w.Observe(Player).Cash);
    }

    [Fact]
    public void ShortRoundTripCannotResetTheFiveDayQuota()
    {
        // Use a one-day lane fixture to make it possible to redock before the window rolls over.
        var input = System.Text.Json.Nodes.JsonNode.Parse(WorldResources.DefaultJson())!;
        var lane = input["lanes"]!.AsArray().Single(l => l!["from"]!.GetValue<string>() == Port
            && l["to"]!.GetValue<string>() == "tayouan")!;
        lane["forwardDays"]![0] = 1; lane["returnDays"]![0] = 1;
        var w = new World(Catalog.Parse(input.ToJsonString()),1625); TradeRoom(w);
        while (Buy(w).Ok) { }
        foreach (var dest in new[] { "tayouan", Port })
        {
            Assert.True(w.Apply(new Order(Player,"sail",dest)).Ok);
            Assert.True(w.Apply(new Order(Player,"tick")).Ok);
            Assert.Equal(dest,w.Observe(Player).Port);
        }
        Assert.Equal(2, w.Day); Assert.False(Buy(w).Ok);
    }

    [Fact]
    public void SameTickLastUnitHasOnlyOneWinnerAndInputPermutationCannotChooseThatWinner()
    {
        string Winner(bool reverse)
        {
            var w = Fresh();
            var rival = w.Actors.First(id => id != Player);
            w.State.Ships[rival].Port = Port; w.State.Ships[rival].Cash = 1_000_000;
            w.State.Ships[rival].Capacity = 200;
            w.State.Markets[Port].Stock[Good] = 1;
            var commands = new[] { new Order(Player, "buy", Good), new Order(rival, "buy", Good) };
            if (reverse) Array.Reverse(commands);
            var before = commands.Select(c => w.Observe(c.Actor).Cash).ToArray();
            var beforeCargo = commands.Select(c => w.Observe(c.Actor).Cargo.GetValueOrDefault(Good)).ToArray();
            var results = w.ApplyBatch(commands);
            Assert.Equal(2, results.Count); Assert.Equal(1, results.Count(r => r.Ok));
            for (int i = 0; i < commands.Length; i++)
            {
                var who = w.Observe(commands[i].Actor);
                Assert.Equal(before[i] - (results[i].Ok ? results[i].Cents : 0L), who.Cash);
                Assert.Equal(beforeCargo[i] + (results[i].Ok ? 1 : 0), who.Cargo.GetValueOrDefault(Good));
            }
            Assert.Equal(0, Stock(w));
            return commands[results[0].Ok ? 0 : 1].Actor;
        }
        Assert.Equal(Winner(false), Winner(true));
    }

    [Fact]
    public void DepartingEstimateRejectsUnfillableOrdersAndUsesTheCarriedReport()
    {
        var w = Fresh(); TradeRoom(w);
        Assert.Null(w.EstimateTrade(Player,"manila",Good,1));
        // Obtain the dated report by docking a real courier rather than fabricating a quote.
        Assert.True(w.Apply(new Order("coast1","sail",Port)).Ok);
        for (int guard=0; guard<120 && w.Observe("coast1").Port!=Port; guard++)
            w.Apply(new Order(Player,"tick"));
        var quote = w.Observe(Player).Known["manila"];
        var e = w.EstimateTrade(Player,"manila",Good,1);
        Assert.NotNull(e); Assert.Equal(quote.Day,e!.QuoteDay);
        Assert.Equal(quote.Source,e.Source); Assert.Equal((long)quote.Bid[Good],e.ExpectedSale);
        Assert.Equal(e.ExpectedSale-e.BuyCents-e.SailingCost,e.NetCents);
        long cash = w.Observe(Player).Cash;
        w.State.Ships[Player].Cash = e.BuyCents - 1;
        Assert.Null(w.EstimateTrade(Player,"manila",Good,1));
        w.State.Ships[Player].Cash = cash;
        w.State.Ships[Player].Capacity = 0;
        Assert.Null(w.EstimateTrade(Player,"manila",Good,1));
        w.State.Ships[Player].Capacity = 200;
        w.State.Ships[Player].Supplies = 0;
        Assert.Null(w.EstimateTrade(Player,"manila",Good,1));
        w.State.Ships[Player].Supplies = 60;
        while (Buy(w).Ok) { }
        Assert.Null(w.EstimateTrade(Player,"manila",Good,1));
    }

    [Fact]
    public void DailyRecoveryMovesBothDeficitAndSurplusTowardTarget()
    {
        int target = Catalog.Parse(WorldResources.DefaultJson()).Goods.Single(x => x.Id == Good).TargetStock;
        foreach (int start in new[] { target - 30, target + 30 })
        {
            var w = Fresh(); w.State.Markets[Port].Stock[Good] = start;
            w.Apply(new Order(Player, "tick"));
            Assert.Equal(start + (target - start) * 7 / 100, Stock(w));
            int last = Stock(w);
            for (int day = 0; day < 180; day++)
            {
                w.Apply(new Order(Player, "tick"));
                int now = Stock(w);
                Assert.InRange(now, Math.Min(last,target), Math.Max(last,target));
                last = now;
            }
            Assert.Equal(target, last);
        }
    }

    [Fact]
    public void TiePriorityRotatesAndEveryCashMovementHasALedgerEntry()
    {
        var winners = new HashSet<string>();
        int number = Fresh().Actors.Count;
        for (int day = 0; day < number; day++)
        {
            var w = Fresh(); TradeRoom(w);
            for (int t=0;t<day;t++) w.Apply(new Order(Player,"tick"));
            var rival = w.Actors.First(id => id != Player);
            w.State.Ships[rival].Port = Port;
            w.State.Ships[rival].Cash = 1_000_000;
            w.State.Markets[Port].Stock[Good] = 1;
            var orders = new[] { new Order(Player,"buy",Good), new Order(rival,"buy",Good) };
            int oldEntries = w.Ledger.Count;
            var results = w.ApplyBatch(orders);
            Assert.Equal(1, results.Count(r => r.Ok));
            int index = results[0].Ok ? 0 : 1; winners.Add(orders[index].Actor);
            var row = Assert.Single(w.Ledger.Skip(oldEntries));
            Assert.Equal(w.Day, row.Day); Assert.Equal(orders[index].Actor, row.Actor);
            Assert.Equal(Port, row.Port); Assert.Equal(Good, row.Target);
            Assert.Equal("buy", row.Kind); Assert.Equal(1,row.Units); Assert.Equal(results[index].Cents,row.Cents);
        }
        Assert.Equal(2, winners.Count);
    }

    [Fact]
    public void AwayPortCannotPeekAtLiveInventory()
    {
        var w = Fresh(); string actor = w.Actors.First(id => id != Player);
        string remote = w.Observe(actor).Port == "manila" ? "yuegang" : "manila";
        Assert.Throws<UnauthorizedAccessException>(() => w.ReadLiveStock(actor, remote, Good));
    }
}
