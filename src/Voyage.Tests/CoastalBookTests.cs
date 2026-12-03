using Voyage.Core;
using Xunit.Abstractions;

namespace Voyage.Tests;

public sealed class CoastalBookTests(ITestOutputHelper log)
{
    private static FreeVoyage Launch(int seed=FreeVoyage.DefaultSeed)=>new(WorldResources.DefaultJson(),seed);
    private static string Signature(FreeBuyerOffer o)=>$"{o.BuyerId}:{o.Port}:{o.Good}:{o.Units}:{o.TotalCents}:{o.DueDate}:{o.Dispatch}";
    private static void Sail(FreeVoyage v,string port)
    {
        int n=v.DaysTo(port);
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;i<n;i++)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    [Fact]
    public void CompetingSlipsHaveDistinctPhysicalBuyersAndEscrowsAndCanBeSelectedWithoutChangingWorld()
    {
        var v=Launch();var w=v.RulesForTest;
        var book=v.Offers();
        Assert.Equal(2,book.Length);
        var ferry=Assert.Single(book.Where(o=>o.BuyerId=="coast2"));
        var coaster=Assert.Single(book.Where(o=>o.BuyerId=="coast4"));
        Assert.NotEqual(ferry.Good,coaster.Good);
        Assert.NotEqual(ferry.Port,coaster.Port);
        Assert.NotEqual(ferry.BuyerName,coaster.BuyerName);
        Assert.NotEqual(ferry.Dispatch,coaster.Dispatch);
        foreach(var o in book)
        {
            Assert.Equal("yuegang",Assert.Single(w.Ledger.Where(e=>e.Actor==o.BuyerId&&e.Kind=="offer-open")).Port);
            Assert.Equal(11000-o.TotalCents,w.Observe(o.BuyerId).Cash);
            Assert.Equal(o.Port,w.Observe(o.BuyerId).Destination);
            Assert.Null(o.LocalMarketCents);
        }
        var worldBefore=w.Hash();
        Assert.False(v.SelectOffer("brass"));
        Assert.True(v.SelectOffer(coaster.BuyerId));
        Assert.Equal(coaster,v.Offer);
        Assert.Equal(worldBefore,w.Hash());

        var raw=Assert.IsType<BuyerOffer>(w.OfferFor(coaster.BuyerId));
        var other=Assert.IsType<BuyerOffer>(w.OfferFor(ferry.BuyerId));
        Assert.NotEqual(raw.Id,other.Id); // Both were signed on the same day.
        var receipt=v.Buy(coaster.Good,coaster.Units);
        Assert.True(receipt.Ok);
        Sail(v,coaster.Port);
        Assert.True(v.Offer!.CanDeliver);
        long before=v.Status.Cash;
        Assert.Equal("offer-berth",w.Apply(new("player","buyer-deliver",other.Id,other.Units)).Reason);
        Assert.Equal(coaster.TotalCents,v.DeliverOffer().Cents);
        Assert.Equal(before+coaster.TotalCents,v.Status.Cash);
        Assert.Equal(coaster.Units,w.Observe(coaster.BuyerId).Cargo[coaster.Good]);
        Assert.DoesNotContain(w.Ledger,e=>e.Actor==ferry.BuyerId&&e.Kind=="offer-cargo");
        Assert.Equal("offer-closed",w.Apply(new("player","buyer-deliver",raw.Id,raw.Units)).Reason);
    }

    [Fact]
    public void RealOriginPricesAndDeadlinesOfferBothProfitableAndUnprofitablePurchasesAcrossOpeningSeeds()
    {
        var receipts=new List<(string signature,long margin,int slack)>();
        for(int seed=42;seed<66;seed++)
        {
            var v=Launch(seed);
            var replay=Launch(seed);
            Assert.Equal(v.Offers().Select(Signature).ToArray(),replay.Offers().Select(Signature).ToArray());
            foreach(var o in v.Offers())
            {
                var cost=v.TradePreview(o.Good,o.Units).BuyCents;
                Assert.True(cost.HasValue);
                receipts.Add((Signature(o),o.TotalCents-cost.Value,o.DaysLeft-o.EtaDays));
            }
        }
        Assert.Contains(receipts,x=>x.margin>0);
        Assert.Contains(receipts,x=>x.margin<0);
        Assert.Contains(receipts,x=>x.slack==1);
        Assert.Contains(receipts,x=>x.slack>=7);
        Assert.True(receipts.Select(x=>x.signature).Distinct().Count()>12);
        log.WriteLine($"FREE_BOOK_STARTS positive={receipts.Count(x=>x.margin>0)} negative={receipts.Count(x=>x.margin<0)} slack={string.Join(",",receipts.Select(x=>x.slack).Distinct().Order())}");
    }

    [Fact]
    public void LaterVisitsUseNewTermsAndSeveralHarborsRatherThanTheSixStopLoop()
    {
        var v=Launch();var w=v.RulesForTest;
        var replay=Launch();
        var sheets=new Dictionary<string,BuyerOffer>();
        for(int i=0;i<200;i++)
        {
            foreach(var o in w.LiveOffers())sheets.TryAdd(o.Id,o);
            v.Tick();replay.Tick();
        }
        Assert.Equal(w.Hash(),replay.RulesForTest.Hash());
        var all=sheets.Values.ToArray();
        Assert.True(all.Length>=12);
        Assert.True(all.Select(x=>x.Port).Distinct().Count()>=4);
        Assert.True(all.Select(x=>x.Good).Distinct().Count()>=5);
        Assert.True(all.Where(x=>x.Buyer=="coast4").Select(x=>x.Charter).Distinct().Count()>=3);
        Assert.Contains(all.GroupBy(x=>(x.Buyer,x.PostedAt)),g=>g.Select(x=>(x.Good,x.Port,x.Charter)).Distinct().Count()>=2);
        Assert.All(all,o=>Assert.Contains(w.Ledger,e=>e.Day==o.PostedDay&&e.Actor==o.Buyer&&e.Port==o.PostedAt&&e.Kind=="offer-open"&&e.Cents==o.TotalCents));
        Assert.All(w.Actors,id=>Assert.True(w.Observe(id).Cash>=0));
        log.WriteLine($"FREE_BOOK_200D sheets={all.Length} buyers={all.Select(o=>o.Buyer).Distinct().Count()} ports={all.Select(o=>o.Port).Distinct().Count()} goods={all.Select(o=>o.Good).Distinct().Count()}");
    }

    [Fact]
    public void ExpiredCopyStaysStaleWhenItsRealBuyerPostsAtAnotherPort()
    {
        var v=Launch();
        var slip=Assert.Single(v.Offers().Where(o=>o.BuyerId=="coast2"));
        Assert.True(v.SelectOffer(slip.BuyerId));
        while(v.Status.Day<=14)v.Tick(); // The labeled ferry has arrived in Tayouan; the player is still in Yuegang.
        var copy=Assert.IsType<FreeBuyerOffer>(v.Offer);
        Assert.Equal("expired",copy.State);
        Assert.Equal(slip.DueDate,copy.DueDate);
        Assert.Equal(slip.Good,copy.Good);
        Assert.Null(copy.LocalMarketCents);
        Assert.Equal("sugar",Assert.IsType<BuyerOffer>(v.RulesForTest.CoastalOffer).Good);
        Assert.DoesNotContain(v.Offers(),o=>o.BuyerId=="coast2"&&o.Good=="sugar");
    }
}
