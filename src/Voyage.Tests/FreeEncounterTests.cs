using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeEncounterTests
{
    private static FreeVoyage Launch()=>new(WorldResources.DefaultJson());

    // Set the fixture's boat and earlier paper, then let the two ordinary sail orders
    // and the real passage/quote exchange determine the time and authenticity of the meeting.
    private static FreeVoyage Cross(int previous,int delivered,bool carry)
    {
        var v=Launch();var w=v.RulesForTest;
        if(carry)Assert.True(v.Buy("silk",4).Ok);
        var other=w.State.Ships["coast1"];
        other.Port="tayouan";other.Origin=other.Destination="";
        other.LegDay=other.Remaining=other.Duration=0;other.Path.Clear();other.Cargo.Clear();other.Supplies=60;
        Assert.True(w.Apply(new("coast1","sail","yuegang")).Ok);
        Assert.True(v.SetCourse("tayouan").Ok);
        var dated=other.Known["tayouan"];
        Quote With(int bid,int day)=>dated with { Day=day,
            Bid=dated.Bid.ToDictionary(x=>x.Key,x=>x.Key=="silk"?bid:x.Value) };
        other.Known.Clear();other.Known["tayouan"]=With(delivered,w.Day);
        w.State.Ships["player"].Known["tayouan"]=With(previous,w.Day-2);
        for(int i=0;i<4;i++)
        {
            v.Tick();
            if(v.LastEncounter is {} m&&m.PartnerId=="coast1")return v;
        }
        Assert.Fail("Fixture boats failed to cross their ordinary passage");
        return v;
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
        Assert.True(v.SelectOffer(papers[0].BuyerId));
        Assert.True(v.Offer!.DaysLeft>=0);
    }
}
