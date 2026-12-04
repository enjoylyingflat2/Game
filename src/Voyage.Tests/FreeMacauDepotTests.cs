using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeMacauDepotTests
{
    private static string Json=>WorldResources.DefaultJson();
    private static void Sail(FreeVoyage v,string port)
    {
        int extra=v.DaysTo(port)+5-v.Status.Supplies;
        if(extra>0)Assert.True(v.Refill(extra).Ok);
        Assert.True(v.SetCourse(port).Ok);
        for(int n=100;v.AtSea&&n>0;n--)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    [Fact]
    public void DepositIsRealCapacityNotAHiddenSaleAndRestoresAtAnotherPort()
    {
        var v=new FreeVoyage(Json);
        Assert.True(v.Buy("silk",5).Ok);
        Assert.True(v.Buy("porcelain",4).Ok);
        Assert.False(v.StoreAtMacau("silk",1).Ok);
        Sail(v,"macau");
        var before=v.Status;
        var quoted=v.Market().Single(x=>x.Id=="silk");
        Assert.True(v.StoreAtMacau("silk",5).Ok);
        Assert.True(v.StoreAtMacau("porcelain",3).Ok);
        Assert.Equal(8,v.MacauDepot.Used);
        Assert.Equal(before with {Cash=before.Cash-8*FreeVoyage.MacauStoreUnitCents,Cargo=1},v.Status);
        Assert.Equal(quoted with {Held=0},v.Market().Single(x=>x.Id=="silk"));
        Assert.False(v.StoreAtMacau("porcelain",1).Ok);
        Assert.False(v.Sell("silk",1).Ok);
        Assert.Contains(v.CaptainBrief(),x=>x.Activity=="macau-depot"&&x.Port=="macau");
        Sail(v,"tayouan");
        Assert.False(v.RetrieveAtMacau("silk",1).Ok);
        string path=Path.Combine(Path.GetTempPath(),"voyage-depot-"+Guid.NewGuid().ToString("N"));
        try
        {
            v.SaveAtDock(path);
            v=FreeVoyage.LoadDockSave(Json,path);
            Assert.Equal(8,v.MacauDepot.Used);
            Assert.Empty(v.MacauDepot.Lots);
            Sail(v,"macau");
            Assert.Equal(5,v.MacauDepot.Lots.Single(x=>x.Good=="silk").Stored);
            var after=v.Status;
            Assert.True(v.RetrieveAtMacau("silk",5).Ok);
            Assert.True(v.RetrieveAtMacau("porcelain",3).Ok);
            Assert.Equal(0,v.MacauDepot.Used);
            Assert.Equal(after with {Cargo=after.Cargo+8},v.Status);
            Assert.False(v.RetrieveAtMacau("silk",1).Ok);
            v.SaveAtDock(path);
            var reopened=FreeVoyage.LoadDockSave(Json,path);
            Assert.Equal(v.Status,reopened.Status);
            Assert.Equal(0,reopened.MacauDepot.Used);
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
    }

    [Fact]
    public void PickingStorageCannotSilentlyBreakLoadedRiverCommitment()
    {
        var v=new FreeVoyage(Json);
        Sail(v,"hoian");
        Assert.True(v.RiverLedgerAction("near"));
        Assert.True(v.Buy("sugar",4).Ok);
        Sail(v,"macau");
        var before=v.Status;
        Assert.Equal(3,v.MacauDepot.Lots.Single(x=>x.Good=="sugar").Reserved);
        Assert.False(v.StoreAtMacau("sugar",2).Ok);
        Assert.Equal(before,v.Status);
        Assert.True(v.StoreAtMacau("sugar",1).Ok);
        Assert.Equal(3,v.RiverLedger!.Loaded);
        Assert.True(v.Sell("sugar",3).Ok);
        Assert.Equal("finished",v.RiverLedger.Phase);
        Assert.Equal(1,v.MacauDepot.Used);
    }
}
