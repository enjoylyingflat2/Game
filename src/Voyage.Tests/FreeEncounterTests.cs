using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeEncounterTests
{
    private static FreeVoyage Launch()=>new(WorldResources.DefaultJson());

    // Set the fixture's boat and earlier paper, then let the two ordinary sail orders
    // and the real passage/quote exchange determine the time and authenticity of the meeting.
    private static FreeVoyage Cross(int previous,int delivered,bool carry,string alternative="")
    {
        var v=Launch();var w=v.RulesForTest;
        if(carry)Assert.True(v.Buy("silk",4).Ok);
        // Park the unrelated traffic off this lane. Any co-timed, fresher quote carried by a
        // third ship could supersede this test paper and legitimately become the headline.
        foreach(var id in w.Actors.Where(id=>id is not ("player" or "coast1")))
        {
            var parked=w.State.Ships[id];
            Moor(parked,"hoian",0);
            parked.Cash=0; // Ordinary merchant policy cannot buy provisions to depart.
        }
        var other=w.State.Ships["coast1"];
        Moor(other,"tayouan",60);
        Assert.True(w.Apply(new("coast1","sail","yuegang")).Ok);
        Assert.True(v.SetCourse("tayouan").Ok);
        var dated=other.Known["tayouan"];
        Quote With(int bid,int day)=>dated with { Day=day,
            Bid=dated.Bid.ToDictionary(x=>x.Key,x=>x.Key=="silk"?bid:x.Value) };
        string quoted=alternative.Length==0?"tayouan":alternative;
        other.Known.Clear();other.Known[quoted]=With(delivered,w.Day) with {Port=quoted};
        var book=w.State.Ships["player"].Known;
        book[quoted]=With(previous,w.Day-2) with {Port=quoted};
        if(quoted!="tayouan")book["tayouan"]=With(400,w.Day-2);
        for(int i=0;i<4;i++)
        {
            v.Tick();
            if(w.Meetings.Any(m=>m.Day==w.Day&&m.First=="player"&&m.Second=="coast1"))return v;
        }
        Assert.Fail($"No physical crossing: player {v.Status.Port}/{v.Status.Destination}, carrier {other.Port}/{other.Destination}, day {w.Day}.");
        return v;
    }

    private static void Moor(ShipState ship,string port,int supplies)
    {
        ship.Port=port;
        ship.Origin=ship.Destination="";
        ship.LegDay=ship.Remaining=ship.Duration=0;
        ship.Path.Clear();
        ship.Cargo.Clear(); // No meaningful quote can trigger this empty ship's reroute rule.
        ship.Supplies=supplies;
    }

    [Theory]
    [InlineData(400,260,true,-560,true)]
    [InlineData(400,470,true,280,true)]
    [InlineData(400,399,true,-4,false)]
    [InlineData(400,400,true,0,false)]
    public void OnlyMaterialHeldLotsOnCourseInterrupt(int prior,int arrived,bool carry,int lotDelta,bool shouldPause)
    {
        var v=Cross(prior,arrived,carry);
        var hint=Assert.IsType<FreeEncounterHint>(v.LastEncounter);
        Assert.Equal("encounter",v.LastEvent!.Kind);
        Assert.Equal("coast1",hint.PartnerId);
        Assert.Equal("跑潮號",hint.PartnerName);
        var q=Assert.Single(hint.Changes.Where(x=>x.Port=="tayouan"&&x.Good=="silk"));
        Assert.Equal((prior,arrived,4L*arrived-4L*prior), (q.OldBidCents!.Value,q.BidCents,q.NominalLotDeltaCents!.Value));
        Assert.Equal((long)lotDelta,q.NominalLotDeltaCents!.Value);
        Assert.Equal(shouldPause,q.NeedsDecision);
        Assert.Equal(shouldPause,hint.NeedsDecision);
        Assert.Equal(v.Status.Remaining,q.EtaDays);
        Assert.Equal(q.AgeNow+q.EtaDays,q.AgeAtArrival);
        Assert.Equal("1628/01/09",q.Date);
        Assert.Equal("1628/01/07",q.OldDate);
        Assert.Equal(q.AgeAtArrival+2,q.OldAgeAtArrival);
        Assert.Contains(q.OldDate!,v.LastEvent.Message);
        Assert.Contains($"{q.OldAgeAtArrival} → {q.AgeAtArrival} 日",v.LastEvent.Message);
        v.Tick();
        Assert.Null(v.LastEncounter);
    }

    [Theory]
    [InlineData(550,549,false)] // A second carrier quotes essentially the same attractive turn.
    [InlineData(550,620,true)]  // A materially better bid still warrants a second decision.
    [InlineData(390,550,true)]  // A quoted harbor turns into a newly attractive destination.
    public void AnotherShipsSmallRevisionToAnAlreadyGoodAlternativeDoesNotStopMe(int old,int next,bool interrupt)
    {
        var v=Cross(old,next,true,"macau");
        var h=Assert.IsType<FreeEncounterHint>(v.LastEncounter);
        var paper=Assert.Single(h.Changes.Where(x=>x.Port=="macau"&&x.Good=="silk"));
        Assert.False(paper.OnCourse);
        Assert.Equal(next,paper.BidCents);
        Assert.Equal(interrupt,paper.NeedsDecision);
        Assert.Equal(interrupt,h.NeedsDecision);
        Assert.Equal(next,Assert.Single(v.Reports().Where(r=>r.Port=="macau"&&r.Good=="silk")).BidCents);
    }

    [Fact]
    public void ReportStillReachesNotebookOnEmptyShipWithoutRequestingPause()
    {
        var v=Cross(400,750,false);
        var hint=Assert.IsType<FreeEncounterHint>(v.LastEncounter);
        Assert.Equal("encounter",v.LastEvent!.Kind);
        Assert.False(hint.NeedsDecision);
        Assert.Empty(hint.Changes);
        Assert.Equal(750,Assert.Single(v.Reports().Where(x=>x.Good=="silk"&&x.Port=="tayouan")).BidCents);
    }

    [Fact]
    public void CopiedSheetsPrioritizeOnTimeTripsWithoutHidingLateOrExpiredHistory()
    {
        FreeBuyerOffer Sheet(string buyer,int left,int eta,bool deliver=false)=>new(
            "silk","生絲",1,300,buyer,"1628/02/01","1628/02/08",left,"tayouan","大員",
            eta,deliver?1:0,left<0?"expired":deliver?"ready":"voyage",deliver,null,buyer,"");
        var papers=new[]{Sheet("a-impossible",3,4),Sheet("b-archived",-1,9),Sheet("c-reachable",7,3),
            Sheet("d-on-deadline",4,4),Sheet("e-unloaded",7,0,true),Sheet("f-older-copy",-8,0),
            Sheet("g-at-deadline-in-port",0,0),Sheet("h-reachable-tie",7,3)};
        Assert.Equal(new[]{"e-unloaded","d-on-deadline","g-at-deadline-in-port","c-reachable",
            "h-reachable-tie","a-impossible","b-archived","f-older-copy"},
            FreeVoyage.SortOwnPapers(papers).Select(c=>c.BuyerId));
    }

    [Fact]
    public void ActiveSkippersSlipsPrecedeReadableButExpiredCopies()
    {
        var v=Launch();
        while(v.Status.Day<=14)v.Tick();
        var papers=v.Offers();
        Assert.Equal(2,papers.Length);
        Assert.Equal("coast4",papers[0].BuyerId);
        Assert.Equal("coast2",papers[1].BuyerId);
        Assert.Equal("expired",papers[1].State);
        Assert.True(v.SelectOffer(papers[1].BuyerId));
        Assert.False(v.Offer!.CanDeliver);
        Assert.Equal("offer-closed",v.DeliverOffer().Reason);
        Assert.True(v.SelectFirstOffer());
        Assert.Equal(papers[0].BuyerId,v.Offer!.BuyerId);
        Assert.True(v.Offer!.DaysLeft>=0);
    }
}
