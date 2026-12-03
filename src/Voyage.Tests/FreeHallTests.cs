using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeHallTests
{
    static FreeVoyage New()=>new(WorldResources.DefaultJson());

    [Fact]
    public void UpgradingAffectsOnlyMyLocalQuotaAtExactCostWithoutMovingTime()
    {
        var v=New();
        var s=v.Status;
        var held=v.Manifest();
        var news=v.Reports();
        var others=v.RulesForTest.State.Ships.Where(x=>x.Key!="player")
            .ToDictionary(x=>x.Key,x=>x.Value.Halls.GetValueOrDefault("yuegang"));
        var hall=Assert.IsType<FreeHallPreview>(v.LocalHall("silk"));
        Assert.Equal((0,6,9,1400L,true),(hall.Level,hall.WindowQuota,hall.NextWindowQuota,hall.NextCostCents,hall.CanBuild));
        Assert.Equal(6,v.TradePreview("silk",1).MaxBuy);
        var first=v.UpgradeHall();
        Assert.True(first.Ok);
        Assert.Equal(1400,first.Cents);
        Assert.Equal(s with {Cash=s.Cash-1400},v.Status);
        Assert.Equal(9,v.TradePreview("silk",1).MaxBuy);
        Assert.Equal(held,v.Manifest());Assert.Equal(news,v.Reports());
        foreach(var (id,level) in others)Assert.Equal(level,v.RulesForTest.State.Ships[id].Halls.GetValueOrDefault("yuegang"));
        foreach(var cost in new[]{2800,4200})
        {
            var built=v.UpgradeHall();
            Assert.True(built.Ok);Assert.Equal(cost,built.Cents);
        }
        Assert.False(v.LocalHall("silk")!.CanBuild);
        Assert.Equal(3,v.LocalHall("silk")!.Level);
        Assert.Equal("level",v.UpgradeHall().Reason);
        var eta=v.DaysTo("tayouan");
        Assert.True(v.SetCourse("tayouan").Ok);
        Assert.Null(v.LocalHall("silk"));Assert.Equal("at-sea",v.UpgradeHall().Reason);
        for(int i=0;i<eta;i++)v.Tick();
        Assert.Equal(0,v.LocalHall("silk")!.Level);
    }

    [Fact]
    public void SaveRestoresMyHallAndTheRemainingQuotaAfterARealPurchase()
    {
        var root=Path.Combine(Path.GetTempPath(),"voyage-halls-"+Guid.NewGuid().ToString("N"));
        try
        {
            var v=New();
            Assert.True(v.Buy("silk",2).Ok);
            Assert.True(v.UpgradeHall().Ok);
            Assert.Equal(7,v.TradePreview("silk",1).MaxBuy);
            v.SaveAtDock(root);
            var again=FreeVoyage.LoadDockSave(WorldResources.DefaultJson(),root);
            Assert.Equal(v.Status,again.Status);
            Assert.Equal(v.LocalHall("silk"),again.LocalHall("silk"));
            Assert.Equal(7,again.TradePreview("silk",1).MaxBuy);
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
