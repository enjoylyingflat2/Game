using Voyage.Core;
using Voyage.Data;
namespace Voyage.Tests;
public class NavigationTests
{
    static Catalog D()=>Catalog.Parse(WorldResources.DefaultJson());
    [Fact] public void ShipCarriesFrozenDatedQuotesAndNoInstantRemoteRefresh()
    {
        var w=new World(D(),7);Assert.False(w.Observe("player").Known.ContainsKey("manila"));
        var q=w.Observe("coast1").Known["manila"];Assert.True(w.Apply(new("coast1","sail","yuegang")).Ok);
        for(int i=0;i<80&&w.Observe("coast1").Port!="yuegang";i++)w.Apply(new("player","wait"));
        w.Apply(new("player","wait"));var delivered=w.Observe("player").Known["manila"];
        Assert.Equal(q.Day,delivered.Day);Assert.Equal(q.Ask["silk"],delivered.Ask["silk"]);
        Assert.True(delivered.Day<w.Day);
        Assert.Throws<UnauthorizedAccessException>(()=>w.ReadLiveStock("player","manila","silk"));
    }
    [Theory][InlineData(0)][InlineData(1)]public void RealRulesCompleteEitherFirstVoyage(int route)
    {
        var trip=new FirstVoyage(WorldResources.DefaultJson());
        foreach(var stage in new[]{"quotes","cargo","departure","encounter","reroute","arrival"})
        {Assert.Equal(stage,trip.StageId);Assert.False(string.IsNullOrEmpty(trip.Summary));trip.Choose(stage=="reroute"?route:0);}
        Assert.True(trip.Finished);Assert.Contains("本航淨利",trip.Summary);
    }
    [Fact] public void MultipleReroutesAtTheSameTickDoNotMoveTheHull()
    {
        var w=new World(D(),1625);
        Assert.True(w.Apply(new("player","sail","manila")).Ok);
        w.Apply(new("player","tick"));w.Apply(new("player","tick"));
        long Pos()
        {
            var s=w.State.Ships["player"];var leg=s.Path[0];
            return leg.Start+((long)leg.End-leg.Start)*s.LegDay/leg.Days;
        }
        var before=Pos();Assert.InRange(before,1L,999_999L);
        int earliest=w.RedirectDays("player","yuegang");
        foreach(var dest in new[]{"tayouan","manila","macau","yuegang"})
        {
            Assert.True(w.Apply(new("player","reroute",dest)).Ok);Assert.Equal(before,Pos());
        }
        Assert.Equal(earliest,w.Observe("player").Remaining);Assert.True(earliest>=2);
    }
    [Fact] public void AllMonthPairsFollowPlannedDaysAndConsumeSupplies()
    {
        var c=D();foreach(var p in c.Ports)foreach(var q in c.Ports.Where(x=>x!=p))foreach(int m in Enumerable.Range(1,12)){
            var w=new World(c,7);w.State.Day=(int)Math.Ceiling((m-1)*365/12.0);var s=w.State.Ships["player"];
            s.Port=p.Id;s.Supplies=120;var plan=c.TravelDays(p.Id,q.Id,m);
            Assert.True(w.Apply(new("player","sail",q.Id)).Ok);
            for(int n=0;n<plan;n++)w.Apply(new("player","tick"));
            Assert.Equal(q.Id,w.Observe("player").Port);Assert.Equal(120-plan,w.Observe("player").Supplies);
        }
    }
}
