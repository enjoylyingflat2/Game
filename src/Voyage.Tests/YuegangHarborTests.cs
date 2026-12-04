using Voyage.Core;

namespace Voyage.Tests;

public class YuegangHarborTests
{
    private static FreeVoyage Launch()=>new(WorldResources.DefaultJson(),FreeVoyage.DefaultSeed);

    [Fact]
    public void KeeperCanReadHeldPorcelainOrSilkWithoutChangingWorld()
    {
        var voyage=Launch();
        Assert.True(voyage.Buy("porcelain",1).Ok);
        var status=voyage.Status;
        var hash=voyage.RulesForTest.Hash();
        var hold=Assert.IsType<FreeTavernClue>(voyage.YuegangClue(true));
        var silk=Assert.IsType<FreeTavernClue>(voyage.YuegangClue(false));
        Assert.False(string.IsNullOrWhiteSpace(hold.Keeper));
        Assert.Equal(hold.Keeper,silk.Keeper);
        Assert.True(hold.UsedHold);
        Assert.Equal("porcelain",hold.Good);
        Assert.Equal(1,hold.Held);
        Assert.False(silk.UsedHold);
        Assert.Equal("silk",silk.Good);
        Assert.Equal(0,silk.Held);
        foreach(var clue in new[]{hold,silk})
        {
            Assert.False(string.IsNullOrWhiteSpace(clue.GoodName));
            var actual=voyage.RulesForTest.Observe("player").Known;
            if(actual.Keys.All(p=>p==status.Port))
            {
                Assert.Null(clue.Lead);
                continue;
            }
            var lead=Assert.IsType<FreeIntelRow>(clue.Lead);
            Assert.NotEqual(status.Port,lead.Port);
            var quote=actual[lead.Port];
            Assert.Equal(quote.Bid[clue.Good],lead.BidCents);
            var report=Assert.Single(voyage.Reports().Where(q=>q.Port==lead.Port&&q.Good==clue.Good));
            Assert.Equal(quote.Day,report.Day);
            Assert.Equal(report.Source,lead.Source);
            Assert.Equal(Assert.Single(voyage.CompareReports(clue.Good,lead.Port).Where(q=>q.Port==lead.Port)).Date,lead.Date);
            Assert.Matches(@"^\d{4}/\d{2}/\d{2}$",lead.Date!);
        }
        Assert.Equal(hash,voyage.RulesForTest.Hash());
        Assert.Equal(status,voyage.Status);
    }

    [Fact]
    public void TavernIsOnlyAvailableWhenDockedAtYuegang()
    {
        var voyage=Launch();
        voyage.RulesForTest.State.Ships["player"].Known.Clear();
        Assert.Null(Assert.IsType<FreeTavernClue>(voyage.YuegangClue(true)).Lead);
        Assert.True(voyage.SetCourse("tayouan").Ok);
        Assert.Null(voyage.YuegangClue(false));
        for(int i=0;i<120&&voyage.Status.Port!="tayouan";i++) voyage.Tick();
        Assert.Equal("tayouan",voyage.Status.Port);
        Assert.Null(voyage.YuegangClue(true));
    }
}
