using System.Diagnostics;
using Voyage.Core;
using Xunit.Abstractions;

namespace Voyage.Tests;

public sealed class FreeDockAuditTests(ITestOutputHelper output):IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"voyage-free-dock-audit-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}

    [Theory]
    [InlineData(243)]
    [InlineData(1000)]
    public void MeasuresDockCheckpointAtManualSessionLengthAndLargerTrip(int finalDay)
    {
        var v=new FreeVoyage(Json);
        while(v.Status.Day<finalDay)v.Tick();
        var watch=Stopwatch.StartNew();
        v.SaveAtDock(root);
        long saveMs=watch.ElapsedMilliseconds;
        watch.Restart();
        var restored=FreeVoyage.LoadDockSave(Json,root);
        long loadMs=watch.ElapsedMilliseconds;
        Assert.Equal(v.Status,restored.Status);
        Assert.Equal(v.RulesForTest.Hash(),restored.RulesForTest.Hash());
        var file=Assert.Single(Directory.GetFiles(Path.Combine(root,"free-voyage"),"*.json"));
        output.WriteLine($"FREE_DOCK_REPLAY day={finalDay} bytes={new FileInfo(file).Length} save_ms={saveMs} load_ms={loadMs}");
    }

    [Fact]
    public void FreeSlotNeverBypassesOrdinaryWorldPendingCharterGuard()
    {
        var v=new FreeVoyage(Json);
        Assert.NotEmpty(v.RulesForTest.LiveOffers());
        v.SaveAtDock(root);
        Assert.Throws<InvalidDataException>(()=>v.RulesForTest.Save(root,"ordinary",SaveArea.Test));
        Assert.Equal(v.Status,FreeVoyage.LoadDockSave(Json,root).Status);
        Assert.Empty(Directory.GetFiles(Path.Combine(root,"test")));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Payload\":null,\"Checksum\":\"x\"}")]
    [InlineData("{\"Payload\":{\"Version\":1,\"CatalogHash\":\"x\",\"Seed\":1,\"Day\":8,\"Steps\":null,\"State\":\"x\"},\"Checksum\":\"x\"}")]
    public void InvalidReplayEnvelopeFailsClosedWithoutDeletingSlot(string malformed)
    {
        var v=new FreeVoyage(Json);v.SaveAtDock(root);
        var path=Path.Combine(root,"free-voyage","slot-dock.json");
        File.WriteAllText(path,malformed);
        Assert.Throws<InvalidDataException>(()=>FreeVoyage.LoadDockSave(Json,root));
        Assert.Equal(malformed,File.ReadAllText(path));
    }
}
