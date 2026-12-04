using Voyage.Core;
using System.Text.Json;

namespace Voyage.Tests;

public sealed class FreeOriginTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"voyage-origin-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}

    [Theory]
    [InlineData("office",20000,60,36)]
    [InlineData("sail-loft",19940,70,36)]
    [InlineData("warehouse",19600,60,40)]
    public void OriginChangesOnlyStartingResourcesAndSurvivesDockReplay(string origin,long cash,int food,int capacity)
    {
        int seed=FreeVoyage.DefaultSeed;
        var canonical=new FreeVoyage(Json,seed);
        var v=new FreeVoyage(Json,seed,origin);
        Assert.Equal((cash,food,capacity),(v.Status.Cash,v.Status.Supplies,v.Status.Capacity));
        Assert.Equal(canonical.Status.Day,v.Status.Day);
        Assert.Equal(canonical.Status.Port,v.Status.Port);
        Assert.Equal(canonical.Ports,v.Ports);
        Assert.Equal(canonical.Market(),v.Market());
        Assert.Equal(canonical.Reports(),v.Reports());
        Assert.Equal(canonical.Ships(0),v.Ships(0));
        int days=v.DaysTo("manila");
        Assert.True(v.SetCourse("manila").Ok);
        for(int i=0;i<days;i++)v.Tick();
        Assert.Equal("manila",v.Status.Port);
        v.SaveAtDock(root);
        var old=FreeVoyage.LoadDockSave(Json,root);
        Assert.Equal(origin,old.Origin.Id);
        Assert.Equal(v.Status,old.Status);
        Assert.Equal(v.RulesForTest.Hash(),old.RulesForTest.Hash());
        using var saved=JsonDocument.Parse(File.ReadAllText(Directory.EnumerateFiles(root,"*.json",SearchOption.AllDirectories).Single()));
        Assert.Equal(origin!="office",saved.RootElement.GetProperty("Payload").TryGetProperty("Origin",out _));
    }

    [Fact]
    public void OpeningWithoutChoosingNeverOverwritesAnExistingBerth()
    {
        var first=new FreeVoyage(Json,FreeVoyage.DefaultSeed,"warehouse");
        first.SaveAtDock(root);
        var other=new FreeVoyage(Json,FreeVoyage.DefaultSeed,"sail-loft");
        Assert.NotEqual(first.Origin.Id,other.Origin.Id);
        var untouched=FreeVoyage.LoadDockSave(Json,root);
        Assert.Equal("warehouse",untouched.Origin.Id);
        Assert.Equal(first.Status,untouched.Status);
        Assert.Throws<ArgumentException>(()=>new FreeVoyage(Json,FreeVoyage.DefaultSeed,"invent-a-role"));
    }
}
