using Voyage.Core;
using Voyage.Data;
using Xunit.Abstractions;

namespace Voyage.Tests;

public sealed class CoastalOfferTests(ITestOutputHelper output)
{
    private static FreeVoyage Launch()=>new(WorldResources.DefaultJson());
    private static FreeBuyerOffer Current(FreeVoyage v)=>Assert.IsType<FreeBuyerOffer>(v.Offer);
    private static void Sail(FreeVoyage v,string destination)
    {
        int days=v.DaysTo(destination);
        Assert.True(v.SetCourse(destination).Ok);
        for(int n=0;n<days;n++)v.Tick();
        Assert.Equal(destination,v.Status.Port);
    }

    [Fact]
    public void TwoClearableOffersTransferRealLotsAndFundTheBuyersOnwardTrade()
    {
        var v=Launch();
        var w=v.RulesForTest;
        var first=Current(v);
        Assert.Equal(("tayouan","silk",4,"渡月號"),(first.Port,first.Good,first.Units,first.BuyerName));
        Assert.Equal("1628/01/09",first.PostedDate);
        Assert.Equal(2,first.DaysLeft-first.EtaDays);
        Assert.Null(first.LocalMarketCents);
        Assert.False(first.CanDeliver);
        Assert.Contains(w.Ledger,e=>e.Actor=="coast2"&&e.Kind=="arrive"&&e.Port=="yuegang"&&e.Day<v.Status.Day);
        var escrow=Assert.Single(w.Ledger.Where(e=>e.Actor=="coast2"&&e.Kind=="offer-open"));
        Assert.Equal(first.TotalCents,escrow.Cents);
        Assert.Equal(("yuegang","silk",4), (escrow.Port,escrow.Target,escrow.Units));
        Assert.Equal(11000-first.TotalCents,w.Observe("coast2").Cash);
        var initial=v.Status.Cash;
        var silk=v.Buy(first.Good,first.Units);
        Assert.True(silk.Ok);
        Assert.True(first.TotalCents>silk.Cents);
        Assert.Equal("offer-berth",v.DeliverOffer().Reason);
        Assert.Equal(initial-silk.Cents,v.Status.Cash);
        Sail(v,first.Port);
        first=Current(v);
        Assert.True(first.CanDeliver);
        Assert.Equal(v.TradePreview(first.Good,first.Units).SellCents,first.LocalMarketCents);
        var oldTender=Assert.IsType<BuyerOffer>(w.CoastalOffer);
        long buyerSilver=w.Observe("coast2").Cash;
        int stock=w.ReadLiveStock("player","tayouan","silk");
        var paid=v.DeliverOffer();
        Assert.Equal((true,first.Units,first.TotalCents),(paid.Ok,paid.Units,paid.Cents));
        Assert.Equal(initial-silk.Cents+first.TotalCents,v.Status.Cash);
        Assert.Equal(0,v.Status.Cargo);
        Assert.Equal(stock,w.ReadLiveStock("player","tayouan","silk")); // Loaded aboard the buyer, not magically supplied to the port.
        var next=Current(v);
        Assert.Equal(("manila","sugar",5),(next.Port,next.Good,next.Units));
        Assert.Equal(5,next.DaysLeft-next.EtaDays);
        Assert.Equal(buyerSilver-next.TotalCents,w.Observe("coast2").Cash); // First payment came only from its old escrow.
        Assert.Equal(first.Units,w.Observe("coast2").Cargo[first.Good]);
        Assert.Contains("實收",v.LastOfferResult);
        Assert.Equal("offer-closed",w.Apply(new("player","buyer-deliver",oldTender.Id,oldTender.Units)).Reason);
        var sugar=v.Buy(next.Good,next.Units);
        Assert.True(sugar.Ok);
        Assert.True(next.TotalCents>sugar.Cents);
        Sail(v,next.Port);
        Assert.True(Current(v).CanDeliver);
        Assert.Contains(w.Ledger,e=>e.Actor=="coast2"&&e.Kind=="sell"&&e.Port=="manila"&&e.Target=="silk"&&e.Units==first.Units);
        Assert.Equal(next.TotalCents,v.DeliverOffer().Cents);
        Assert.Equal(initial-silk.Cents-sugar.Cents+first.TotalCents+next.TotalCents,v.Status.Cash);
        Assert.NotEqual(next.Port,Current(v).Port);
        output.WriteLine($"FREE_OFFER_EVIDENCE tayouan silk paid={first.TotalCents} cost={silk.Cents}; manila sugar paid={next.TotalCents} cost={sugar.Cents}");
    }

    [Fact]
    public void IgnoringOneAllowsOrdinaryTradeAndDoesNotRevealItsReplacementRemotely()
    {
        var v=Launch();
        var first=Current(v);
        Assert.True(v.Buy(first.Good,first.Units).Ok);
        Assert.True(v.Buy("porcelain",1).Ok);
        Sail(v,"macau");
        Assert.True(v.Sell("porcelain",1).Ok);
        while(Current(v).DaysLeft>=0)v.Tick();
        var missed=Current(v);
        Assert.Equal(("expired","silk",first.Units),(missed.State,missed.Good,missed.Held));
        Assert.False(missed.CanDeliver);
        Assert.Null(v.LastOfferResult); // A signed expiry can be inferred; no message or new terms teleport to Macau.
        Assert.Equal("offer-closed",v.DeliverOffer().Reason);
        var other=Assert.IsType<BuyerOffer>(v.RulesForTest.CoastalOffer);
        Assert.Equal("sugar",other.Good);
        Assert.Contains(v.RulesForTest.Ledger,e=>e.Kind=="offer-refund"&&e.Cents==first.TotalCents&&e.Port=="tayouan");
        Sail(v,"tayouan");
        Assert.Equal("sugar",Current(v).Good);
        Assert.Contains(first.DueDate,v.LastOfferResult);
        Assert.Equal(first.Units,v.Status.Cargo);
        Assert.True(v.Sell(first.Good,first.Units).Ok);
    }

    [Fact]
    public void EscrowCapacityAndDeadlineAreAtomicAndDayOfExpiryIsStillTradable()
    {
        var catalog=Catalog.Parse(WorldResources.DefaultJson());
        var ordinary=new World(catalog,1628);
        var w=new World(catalog,1628,false,[],true);
        static Order Post(int n,int unit=450)=>new("coast2","buyer-offer","silk",n,Offer:new("yuegang","silk",unit,2));
        Assert.Equal("offer",ordinary.Apply(Post(2)).Reason);
        var buyer=w.State.Ships["coast2"];
        buyer.Capacity=4;
        long before=buyer.Cash;
        string beforeHash=w.Hash();
        Assert.Equal("capacity",w.Apply(Post(5)).Reason);
        Assert.Equal("cash",w.Apply(Post(4,50_000)).Reason);
        Assert.Equal(beforeHash,w.Hash());
        Assert.True(w.Apply(Post(4)).Ok);
        var tender=Assert.IsType<BuyerOffer>(w.CoastalOffer);
        Assert.Equal(before-tender.TotalCents,buyer.Cash);
        Assert.Equal(0,w.TradePreview("coast2","porcelain",1).MaxBuy);
        Assert.Equal("capacity",w.Apply(new("coast2","buy","porcelain")).Reason);
        Assert.Equal("offer-itinerary",w.Apply(new("coast2","sail","manila")).Reason);
        Assert.True(w.Apply(new("coast2","sail",tender.Port)).Ok);
        Assert.True(w.Apply(new("player","buy","silk",4)).Ok);
        Order handover=new("player","buyer-deliver",tender.Id,tender.Units);
        Assert.Equal("offer-wait",w.Apply(handover).Reason);
        while(w.Day<tender.DueDay)Assert.True(w.Apply(new("player","tick")).Ok);
        Assert.Equal("offer-lot",w.Apply(handover with {Quantity=3}).Reason);
        Assert.True(w.Apply(handover).Ok);
        Assert.Null(w.CoastalOffer);
        Assert.Equal("offer-closed",w.Apply(handover).Reason);

        var expired=new World(catalog,1628,false,[],true);
        Assert.True(expired.Apply(Post(4)).Ok);
        var unfilled=Assert.IsType<BuyerOffer>(expired.CoastalOffer);
        while(expired.Day<=unfilled.DueDay)expired.Apply(new("player","tick"));
        Assert.Null(expired.CoastalOffer);
        Assert.Empty(expired.Observe("coast2").Cargo);
        Assert.Equal(before,expired.Observe("coast2").Cash);
        Assert.Equal("offer-closed",expired.Apply(handover).Reason);
        Assert.Single(expired.Ledger.Where(e=>e.Kind=="offer-refund"));
    }
}
