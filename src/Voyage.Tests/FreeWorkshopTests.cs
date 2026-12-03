using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeWorkshopTests
{
    private static string Json=>WorldResources.DefaultJson();

    private static void Sail(FreeVoyage v,string port)
    {
        int refill=v.DaysTo(port)+5-v.Status.Supplies;
        if(refill>0)Assert.True(v.Refill(refill).Ok);
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;v.AtSea&&i<120;i++)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    [Theory]
    [InlineData("wide",48,1)]
    [InlineData("light",36,2)]
    public void OnlyEarnedRefitChangesRealShipAndReplays(string rig,int capacity,int rushes)
    {
        var v=new FreeVoyage(Json);
        var start=v.Status;
        Assert.False(v.InstallRig(rig));
        Assert.Equal(start,v.Status);
        Sail(v,"hoian");
        Assert.True(v.RiverLedgerAction("near"));
        Assert.True(v.Buy("sugar",3).Ok);
        Sail(v,"macau");
        Assert.True(v.Sell("sugar",3).Ok);
        Assert.True(v.RigJobReady);
        Assert.False(v.InstallRig(rig));
        Sail(v,"yuegang");
        Assert.True(v.Workshop.CanInstall);
        var before=v.Status;
        Assert.True(v.InstallRig(rig));
        Assert.Equal((before.Cash-FreeVoyage.RefitCostCents,before.Day,before.Supplies,capacity,rushes),
            (v.Status.Cash,v.Status.Day,v.Status.Supplies,v.Status.Capacity,v.Workshop.Rushes));
        Assert.False(v.InstallRig(rig=="wide"?"light":"wide"));
        string path=Path.Combine(Path.GetTempPath(),"voyage-workshop-"+Guid.NewGuid().ToString("N"));
        try
        {
            v.SaveAtDock(path);
            var saved=FreeVoyage.LoadDockSave(Json,path);
            Assert.Equal(v.Status,saved.Status);
            Assert.Equal(rig,saved.Workshop.Installed);
            int days=saved.DaysTo("manila");
            if(saved.Status.Supplies<days+6)Assert.True(saved.Refill(days+6-saved.Status.Supplies).Ok);
            Assert.True(saved.SetCourse("manila").Ok);
            int departure=saved.Status.Day;
            for(int i=0;i<rushes;i++)Assert.True(saved.PressFullSail());
            Assert.Equal(days-rushes*2,saved.Status.Remaining);
            Assert.Equal(departure+rushes,saved.Status.Day);
            Assert.False(saved.PressFullSail());
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
    }
}
