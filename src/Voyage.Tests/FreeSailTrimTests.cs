using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeSailTrimTests
{
    private static string Json=>WorldResources.DefaultJson();

    [Fact]
    public void ARealTailwindCoversTwoPassageDaysButUsesThreeRationsAndReplays()
    {
        var v=new FreeVoyage(Json);
        Assert.False(v.PressFullSail());
        Assert.True(v.SetCourse("manila").Ok);
        Assert.True(v.SailTrim.Available);
        var before=v.Status;
        var from=v.Ships(0).Single(s=>s.Player);
        Assert.True(v.PressFullSail());
        var after=v.Status;
        var to=v.Ships(0).Single(s=>s.Player);
        Assert.NotEqual((from.Lat,from.Lon),(to.Lat,to.Lon));
        Assert.Equal((before.Day+1,before.Remaining-2,before.Supplies-3),(after.Day,after.Remaining,after.Supplies));
        Assert.Equal((before.Destination,before.Cargo,before.Cash),(after.Destination,after.Cargo,after.Cash));
        Assert.False(v.PressFullSail());
        Assert.Equal(after,v.Status);
        for(int i=0;v.AtSea&&i<120;i++)v.Tick();
        Assert.Equal("manila",v.Status.Port);
        Assert.Equal(before.Day+before.Remaining-1,v.Status.Day);
        string root=Path.Combine(Path.GetTempPath(),"voyage-sail-"+Guid.NewGuid().ToString("N"));
        try
        {
            v.SaveAtDock(root);
            var loaded=FreeVoyage.LoadDockSave(Json,root);
            Assert.Equal(v.Status,loaded.Status);
            Assert.Equal(v.Visits.ToArray(),loaded.Visits.ToArray());
        }
        finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }

    [Fact]
    public void CannotConsumeTheLastSafeDayOfSupplies()
    {
        var v=new FreeVoyage(Json);
        Assert.True(v.SetCourse("manila").Ok);
        var ship=v.RulesForTest.State.Ships["player"];
        ship.Supplies=ship.Remaining;
        var before=v.Status;
        Assert.False(v.PressFullSail());
        Assert.Equal(before,v.Status);
    }
}
