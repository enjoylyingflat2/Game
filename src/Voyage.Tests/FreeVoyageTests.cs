using Voyage.Core;

namespace Voyage.Tests;

public class FreeVoyageTests
{
    private static FreeVoyage Launch(int seed=FreeVoyage.DefaultSeed)=>new(WorldResources.DefaultJson(),seed);
    private static void SailTo(FreeVoyage voyage,string port)
    {
        if(voyage.Status.Port==port)return;
        var planned=voyage.DaysTo(port);
        Assert.True(planned>0);
        Assert.True(voyage.SetCourse(port).Ok);
        Assert.Equal(port,voyage.Status.Destination);
        for(int i=0;i<planned;i++) voyage.Tick();
        Assert.Equal(port,voyage.Status.Port);
        Assert.Equal("arrival",voyage.LastEvent?.Kind);
    }

    [Fact]
    public void AnyHarborCanBeVisitedAndPlayerCanChooseCargoWithoutTutorial()
    {
        var v=Launch();var start=v.Status;
        Assert.Equal("yuegang",start.Port);
        Assert.Equal(6,v.Ports.Count);
        Assert.Equal(8,v.Market().Length);
        Assert.All(v.Ports,p=>Assert.NotEmpty(p.Specialty));
        var first=v.Buy("silk",1);var second=v.Buy("porcelain",1);
        Assert.True(first.Ok);Assert.True(second.Ok);
        Assert.Equal(2,v.Status.Cargo);
        Assert.Equal(start.Cash-first.Cents-second.Cents,v.Status.Cash);
        SailTo(v,"tayouan");
        var selling=v.Sell("silk",1);Assert.True(selling.Ok);
        Assert.Equal(1,v.Status.Cargo);
        var before=v.Status;var refill=v.Refill(5);Assert.True(refill.Ok);
        Assert.Equal(before.Cash-refill.Cents,v.Status.Cash);
        Assert.Equal(before.Supplies+5,v.Status.Supplies);
        foreach(var port in v.Ports.Where(p=>p.Id!="tayouan"&&p.Id!="yuegang"))
        {
            if(v.Status.Supplies<v.DaysTo(port.Id)) Assert.True(v.Refill(120-v.Status.Supplies).Ok);
            SailTo(v,port.Id);
        }
        Assert.Equal(new[]{"hoian","macau","manila","nagasaki","tayouan","yuegang"},v.Visits.Select(x=>x.Port).Distinct().Order().ToArray());
    }

    [Fact]
    public void RealSeaMovementFixtureDoesNotMutateTimeAndTurnsInPlace()
    {
        var v=Launch();
        var before=v.Status;
        Assert.True(v.SetCourse("manila").Ok);
        var start=v.Ships(0).Single(x=>x.Player);
        var partial=v.Ships(.5).Single(x=>x.Player);
        Assert.NotEqual((start.Lat,start.Lon),(partial.Lat,partial.Lon));
        var track=v.ActiveCourse(.5);
        Assert.Equal(new FreePoint(partial.Lat,partial.Lon),track[0]);
        var end=v.Ports.Single(p=>p.Id=="manila");
        Assert.Equal(end.Lat,track[^1].Lat,6);Assert.Equal(end.Lon,track[^1].Lon,6);
        Assert.Equal(before.Day,v.Status.Day);
        Assert.Equal(before.Supplies,v.Status.Supplies);
        Assert.InRange(partial.HeadingDegrees,0,359.999999);
        Assert.Empty(v.Market());
        Assert.False(v.Buy("silk",1).Ok);
        Assert.False(v.Refill(5).Ok);
        var previous=v.Ships(1).Single(x=>x.Player);
        v.Tick();
        var from=v.Ships(0).Single(x=>x.Player);
        Assert.Equal(previous.Lat,from.Lat,4);Assert.Equal(previous.Lon,from.Lon,4);
        Assert.Equal(before.Day+1,v.Status.Day);
        Assert.Equal(before.Supplies-1,v.Status.Supplies);
        Assert.True(v.SetCourse("macau").Ok);
        var turned=v.Ships(0).Single(x=>x.Player);
        Assert.Equal(from.Lat,turned.Lat,4);Assert.Equal(from.Lon,turned.Lon,4);
        Assert.Equal("macau",v.Status.Destination);
    }

    [Fact]
    public void NpcShipsActuallyMoveAndTheirSalesAreInTheSharedLedger()
    {
        var v=Launch();var initial=v.Ships(0).Where(x=>!x.Player).ToDictionary(x=>x.Id);
        Assert.Equal(7,initial.Count);
        for(int i=0;i<35;i++) v.Tick();
        Assert.Contains(v.Ships(0),x=>!x.Player&&(x.Lat!=initial[x.Id].Lat||x.Lon!=initial[x.Id].Lon));
        Assert.Contains(v.RulesForTest.Ledger,e=>e.Actor!="player"&&e.Kind=="arrive");
        Assert.Contains(v.RulesForTest.Ledger,e=>e.Actor!="player"&&e.Kind=="sell");
        Assert.Throws<UnauthorizedAccessException>(()=>v.RulesForTest.ReadLiveStock("player","manila","silk"));
        foreach(var q in v.Reports())
        {
            var delivered=v.RulesForTest.Observe("player").Known[q.Port];
            Assert.Equal(delivered.Day,q.Day);
            Assert.Equal(delivered.Bid[q.Good],q.BidCents);
            Assert.NotEmpty(q.Source);
        }
    }

    [Fact]
    public void AQuantityQuoteUsesTheSameExactCentsAndLimitsAsOneBatchCommand()
    {
        var v=Launch();
        var initial=v.Status;
        var before=v.RulesForTest.Hash();
        var preview=v.TradePreview("silk",3);
        Assert.Equal(3,preview.Quantity);
        Assert.True(preview.MaxBuy>=3);
        Assert.Equal(0,preview.MaxSell);
        Assert.NotNull(preview.BuyCents);Assert.Null(preview.SellCents);
        Assert.Equal(before,v.RulesForTest.Hash()); // Looking cannot set stock, quota, or cash.
        var impossible=v.TradePreview("silk",preview.MaxBuy+1);
        Assert.Null(impossible.BuyCents);
        Assert.NotEmpty(impossible.BuyBlock);
        Assert.False(v.Buy("silk",preview.MaxBuy+1).Ok);
        Assert.Equal(before,v.RulesForTest.Hash());

        var buy=v.Buy("silk",3);
        Assert.True(buy.Ok);
        Assert.Equal(preview.BuyCents!.Value,buy.Cents);
        Assert.Equal(initial.Cash-buy.Cents,v.Status.Cash);
        Assert.Equal(3,v.Status.Cargo);
        Assert.Equal(3,Assert.Single(v.RulesForTest.Ledger.Where(e=>e.Actor=="player"&&e.Kind=="buy")).Units);
        var postBuy=v.TradePreview("silk",3);
        Assert.Equal(3,postBuy.MaxSell);
        Assert.Equal(preview.MaxBuy-3,postBuy.MaxBuy);

        SailTo(v,"tayouan");
        var salePreview=v.TradePreview("silk",3);
        var noMore=v.TradePreview("silk",4);
        Assert.Null(noMore.SellCents);
        Assert.Equal(3,noMore.MaxSell);
        long beforeSale=v.Status.Cash;
        var sale=v.Sell("silk",3);
        Assert.True(sale.Ok);
        Assert.Equal(salePreview.SellCents!.Value,sale.Cents);
        Assert.Equal(beforeSale+sale.Cents,v.Status.Cash);
        Assert.Equal(0,v.Status.Cargo);
        Assert.Equal(3,Assert.Single(v.RulesForTest.Ledger.Where(e=>e.Actor=="player"&&e.Kind=="sell")).Units);
    }

    [Fact]
    public void MaximumBuyHonorsCashCapacityAndActualLastPiecePrices()
    {
        var v=Launch();
        var two=v.TradePreview("silk",2).BuyCents!.Value;
        var three=v.TradePreview("silk",3).BuyCents!.Value;
        var player=v.RulesForTest.State.Ships["player"];
        player.Cash=three-1; // Cannot pay the third, even with available quota and room.
        var cashLimit=v.TradePreview("silk",2);
        Assert.Equal(2,cashLimit.MaxBuy);
        Assert.Equal(two,cashLimit.BuyCents!.Value);
        Assert.Contains("現金不足",v.TradePreview("silk",3).BuyBlock);
        player.Capacity=1;
        Assert.Equal(1,v.TradePreview("silk",1).MaxBuy);
        player.Capacity=36;
        v.RulesForTest.State.Markets[player.Port].Stock["silk"]=1;
        Assert.Equal(1,v.TradePreview("silk",1).MaxBuy);
        Assert.Contains("存貨不足",v.TradePreview("silk",2).BuyBlock);
    }

    [Fact]
    public void MixedHoldReportsRemainUsableUnderwayAndUnknownDestinationIsPinned()
    {
        var v=Launch();
        Assert.True(v.Buy("silk",3).Ok);
        Assert.True(v.Buy("porcelain",1).Ok);
        var missing=v.Ports.First(p=>p.Id!=v.Status.Port&&!v.RulesForTest.Observe("player").Known.ContainsKey(p.Id));
        Assert.True(v.SetCourse(missing.Id).Ok);
        Assert.Empty(v.Market()); // Still no remote real-time market.
        Assert.Equal(0,v.TradePreview("silk",3).MaxSell);
        Assert.Equal(new[]{("silk",3),("porcelain",1)},v.Manifest().Take(2).Select(g=>(g.Id,g.Held)).ToArray());
        foreach(string good in new[]{"silk","porcelain"})
        {
            var rows=v.CompareReports(good,"macau");
            var focus=rows[0];
            Assert.True(focus.Focused);
            Assert.Equal(missing.Id,focus.Port);
            Assert.Equal(v.Status.Remaining,focus.DaysToPort);
            Assert.Null(focus.BidCents);Assert.Null(focus.Date);Assert.Null(focus.AgeAtArrival);Assert.Null(focus.Source);
            Assert.InRange(rows.Length,1,3);
        }
    }

    [Fact]
    public void ActualOppositeDirectionCrossingsRaiseSeaEvents()
    {
        var v=Launch();
        // Fixture controls only the other hull's starting position. The two ships must
        // actually set sail, cross on the same edge and exchange real reports through World.
        var carrier=v.RulesForTest.State.Ships["coast1"];
        carrier.Port="tayouan";carrier.Destination="";carrier.Origin="";
        carrier.LegDay=carrier.Remaining=carrier.Duration=0;
        carrier.Path.Clear();carrier.Cargo.Clear();carrier.Supplies=60;
        Assert.True(v.RulesForTest.Apply(new("coast1","sail","yuegang")).Ok);
        Assert.True(v.SetCourse("tayouan").Ok);
        var eventDays=new List<int>();
        for(int i=0;i<3;i++)
        {
            v.Tick();
            if(v.LastEvent?.Kind!="encounter")continue;
            eventDays.Add(v.Status.Day);
            Assert.Contains("遇見",v.LastEvent.Message);
        }
        Assert.Contains(v.RulesForTest.Meetings,m=>eventDays.Contains(m.Day)&&m.First=="player"&&m.Second=="coast1");
        Assert.Contains(v.Reports(),q=>q.Port=="tayouan"&&q.Day>=8&&q.Source.Length>0);
        foreach(string good in new[]{"silk","porcelain"})
        {
            var q=v.Reports().Single(q=>q.Port=="tayouan"&&q.Good==good);
            var focus=v.CompareReports(good,"manila")[0];
            Assert.True(focus.Focused);
            Assert.Equal(q.Port,focus.Port);
            Assert.Equal(q.BidCents,focus.BidCents);
            Assert.Equal(q.Source,focus.Source);
            Assert.Equal(v.Status.Day-q.Day,focus.AgeNow);
            Assert.Equal(v.Status.Day-q.Day+v.Status.Remaining,focus.AgeAtArrival);
            Assert.Equal($"1628/01/{q.Day+1:00}",focus.Date);
        }
    }
}
