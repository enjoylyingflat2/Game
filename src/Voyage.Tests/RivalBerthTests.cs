using Voyage.Core;

namespace Voyage.Tests;

public sealed class RivalBerthTests
{
    static FreeVoyage Launch()=>new(WorldResources.DefaultJson());
    static FreeRivalDeparture FollowBerth(FreeVoyage v,bool requireNow=false)
    {
        for(int i=0;i<100;i++)
        {
            var notice=v.YuegangDepartures().FirstOrDefault(d=>!requireNow||d.DepartureDay==v.Status.Day-1);
            if(notice!=null)return notice;
            v.Tick();
        }
        Assert.Fail("Deterministic merchant fleet never loaded cargo and put to sea from Yuegang.");
        return null!;
    }

    [Fact]
    public void TavernSharesOnlyVouchedLocalDepartureAndAlreadyDeliveredCounterquote()
    {
        var v=Launch();
        var note=FollowBerth(v);
        var w=v.RulesForTest;
        var receipt=Assert.Single(w.Ledger.Where(e=>e.Kind=="sail"&&e.Port=="yuegang"&&
            e.Day==note.DepartureDay&&e.Actor==note.RivalId));
        int net=w.Ledger.TakeWhile(e=>!ReferenceEquals(e,receipt)).Where(e=>e.Actor==receipt.Actor&&
            e.Day==receipt.Day&&e.Port==receipt.Port&&e.Target==note.Good&&(e.Kind is "buy" or "sell"))
            .Sum(e=>e.Kind=="buy"?e.Units:-e.Units);
        Assert.Equal(note.Units,net);
        Assert.True(net>0);
        Assert.Equal(receipt.Target,note.Port);
        Assert.Equal(receipt.Day+receipt.Units,note.RivalPlannedArrivalDay);
        Assert.Equal(v.DaysTo(note.Port),note.PlayerEtaDays);
        Assert.Equal(note.RivalPlannedArrivalDay-v.Status.Day-note.PlayerEtaDays,note.ArrivalLeadDays);
        Assert.False(note.SharesCargo);
        Assert.Equal(v.Reports().SingleOrDefault(q=>q.Port==note.Port&&q.Good==note.Good),note.DeliveredQuote);
        Assert.Empty(v.YuegangDepartures("not-a-good"));
        Assert.All(v.YuegangDepartures(note.Good),x=>Assert.Equal(note.Good,x.Good));

        var now=w.Hash();
        _=v.YuegangDepartures(note.Good);
        Assert.Equal(now,w.Hash());
        var buy=v.Buy(note.Good,1);
        Assert.True(buy.Ok);
        Assert.True(Assert.Single(v.YuegangDepartures(note.Good).Where(o=>o.RivalId==note.RivalId&&
            o.DepartureDay==note.DepartureDay)).SharesCargo);
    }

    [Fact]
    public void LaterRealDiversionCannotRewriteOriginalSailNoticeAndPaperIsLocalAndAgesOut()
    {
        var v=Launch();var note=FollowBerth(v,true);var w=v.RulesForTest;
        var rival=w.Observe(note.RivalId);
        Assert.Equal(note.Port,rival.Destination);
        string alternate=v.Ports.Where(p=>p.Id!=note.Port).Select(p=>p.Id)
            .First(p=>w.RedirectDays(note.RivalId,p)<=rival.Supplies);
        Assert.True(w.Apply(new(note.RivalId,"reroute",alternate)).Ok);
        Assert.Contains(v.YuegangDepartures(),d=>d==note);
        Assert.True(v.SetCourse("macau").Ok);
        Assert.Empty(v.YuegangDepartures()); // No new visibility on this coast from the sea.
        while(v.AtSea)v.Tick();
        Assert.Empty(v.YuegangDepartures());
        Assert.True(v.SetCourse("yuegang").Ok);
        while(v.AtSea)v.Tick();
        Assert.DoesNotContain(v.YuegangDepartures(),d=>d.RivalId==note.RivalId&&d.DepartureDay==note.DepartureDay);
    }
}
