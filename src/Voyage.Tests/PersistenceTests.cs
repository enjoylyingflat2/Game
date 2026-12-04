using System.Text.Json;
using System.Text.Json.Nodes;
using Voyage.Core;
using Voyage.Data;
using Xunit;

namespace Voyage.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "voyage-save-test-" + Guid.NewGuid().ToString("N"));
    private readonly Catalog cat = Catalog.Parse(WorldResources.DefaultJson());
    private static readonly Order Tick = new("player", "tick");
    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
    private static void Advance(World w, int days) { for (int i = 0; i < days; i++) Assert.True(w.Apply(Tick).Ok); }

    [Fact]
    public void MidVoyageSavePlusThirtyDaysMatchesContinuousBranch()
    {
        var world = new World(cat, 172);
        Assert.True(world.Apply(new("player", "buy", "silk", 1)).Ok);
        Assert.True(world.Apply(new("player", "sail", "manila")).Ok);
        Advance(world, 1); Assert.True(world.Observe("player").Remaining > 0);
        world.Next("weather-test", 90);
        world.Save(root, "crossing", SaveArea.Test);
        var restored = World.Load(cat, root, "crossing", SaveArea.Test);
        Assert.Equal(world.Hash(), restored.Hash());
        Assert.Equal(world.Next("weather-test", 90), restored.Next("weather-test", 90));
        for (int i = 0; i < 30; i++)
        {
            Advance(world, 1); Advance(restored, 1);
            Assert.Equal(world.Hash(), restored.Hash());
        }
        Assert.Equal(31, restored.Day);
        Assert.True(world.Apply(new("player", "sell", "silk")).Ok);
        Assert.True(restored.Apply(new("player", "sell", "silk")).Ok);
        Assert.Equal(world.Hash(), restored.Hash());
    }
    [Fact]
    public void InterruptedAndCorruptedTempNeverReplaceExistingSlot()
    {
        var world = new World(cat, 5); world.Save(root, "one", SaveArea.Test);
        string old = world.Hash();
        Advance(world, 2);
        Assert.Throws<IOException>(() => world.SaveAtomic(root, "one", SaveArea.Test, _ => throw new IOException("斷寫")));
        Assert.Equal(old, World.Load(cat, root, "one", SaveArea.Test).Hash());
        Assert.Throws<InvalidDataException>(() => world.SaveAtomic(root, "one", SaveArea.Test, p => File.WriteAllText(p, "{}")));
        Assert.Equal(old, World.Load(cat, root, "one", SaveArea.Test).Hash());
        Assert.Empty(Directory.GetFiles(Path.Combine(root, "test"), "*.tmp"));
        world.Save(root, "one", SaveArea.Test);
        Assert.Equal(world.Hash(), World.Load(cat, root, "one", SaveArea.Test).Hash());
    }
    [Fact]
    public void SameSlotNameHasSeparatePlayAndTestStorage()
    {
        var w = new World(cat, 9); w.Save(root, "slot1", SaveArea.Play);
        Advance(w, 1); w.Save(root, "slot1", SaveArea.Test);
        Assert.Equal(0, World.Load(cat, root, "slot1", SaveArea.Play).Day);
        Assert.Equal(1, World.Load(cat, root, "slot1", SaveArea.Test).Day);
        Assert.Throws<ArgumentException>(() => w.Save(root, "../play/slot1", SaveArea.Test));
    }
    [Fact]
    public void InvalidSeaLegCannotReplaceHealthySlot()
    {
        var w = new World(cat, 3);
        Assert.True(w.Apply(new("player","sail","manila")).Ok);
        w.Save(root,"trip",SaveArea.Test); string before=w.Hash();
        var atSea=w.State.Ships["player"];
        atSea.Path[0]=atSea.Path[0] with { Days = int.MaxValue };
        Assert.Throws<InvalidDataException>(() => w.Save(root,"trip",SaveArea.Test));
        Assert.Equal(before,World.Load(cat,root,"trip",SaveArea.Test).Hash());
    }
    [Fact]
    public void MidSeaRerouteAndReloadAdvanceThroughTheSameLegs()
    {
        var w = new World(cat,3);
        Assert.True(w.Apply(new("player","sail","manila")).Ok);
        Advance(w,1);
        Assert.True(w.Apply(new("player","reroute","tayouan")).Ok);
        w.Save(root,"turn",SaveArea.Test);
        var loaded=World.Load(cat,root,"turn",SaveArea.Test);
        while(w.Observe("player").Port=="")
        {
            Advance(w,1); Advance(loaded,1); Assert.Equal(w.Hash(),loaded.Hash());
        }
        Assert.Equal("tayouan",loaded.Observe("player").Port);
    }
    [Fact]
    public void UnknownVersionChangedChecksumAndIncompatibleDataAreRejected()
    {
        var w = new World(cat, 9); w.Save(root, "slot1", SaveArea.Test);
        string file = Directory.GetFiles(Path.Combine(root,"test"), "*.json").Single();
        string original = File.ReadAllText(file);
        var json = JsonNode.Parse(original)!.AsObject();
        json["Version"] = 2; File.WriteAllText(file, json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => World.Load(cat, root, "slot1", SaveArea.Test));
        json = JsonNode.Parse(original)!.AsObject();
        json["State"]!["Day"] = 42; File.WriteAllText(file, json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => World.Load(cat, root, "slot1", SaveArea.Test));
        File.WriteAllText(file, original);
        var otherJson = JsonNode.Parse(WorldResources.DefaultJson())!.AsObject();
        otherJson["goods"]![0]!["name"] = "不同貨物表";
        var other = Catalog.Parse(otherJson.ToJsonString());
        Assert.Throws<InvalidDataException>(() => World.Load(other, root, "slot1", SaveArea.Test));
    }
    [Fact]
    public void IndependentStreamsDoNotInfluenceOtherStreams()
    {
        var a = new World(cat, 287); var b = new World(cat, 287);
        var first = a.Next("wind", 1_000_000);
        Assert.Equal(first, b.Next("wind", 1_000_000));
        for (int i=0;i<73;i++) a.Next("rival", 999);
        Assert.Equal(a.Next("wind", 1_000_000), b.Next("wind", 1_000_000));
        Assert.NotEqual(a.Hash(), b.Hash());
    }
    [Fact]
    public void ReplayAndJsonRoundTripLocateFirstDifferentDayAndCommand()
    {
        var a = new World(cat, 7, true); var b = new World(cat, 7, true);
        Order[] prefix = [new("player","buy","silk"), Tick, Tick];
        foreach(var c in prefix) { a.Apply(c); b.Apply(c); }
        a.Apply(new("player", "sell", "silk")); b.Apply(Tick);
        var tape = a.CaptureReplay();
        var roundTripped = JsonSerializer.Deserialize<ReplayTape>(JsonSerializer.Serialize(tape))!;
        Assert.Null(World.VerifyReplay(cat, roundTripped));
        Assert.Null(World.CompareReplays(tape, roundTripped));
        var diff = World.CompareReplays(tape,b.CaptureReplay());
        Assert.NotNull(diff); Assert.Equal(3,diff!.Step); Assert.Equal(2,diff.Day); Assert.Equal("command",diff.Reason);
        var shortened = tape with { Frames = tape.Frames.Take(2).ToArray() };
        Assert.Equal("length", World.CompareReplays(tape,shortened)!.Reason);
        var changed = tape.Frames.ToArray(); changed[2] = changed[2] with { Hash = new string('0',64) };
        var drift = World.VerifyReplay(cat,tape with { Frames = changed });
        Assert.Equal(2,drift!.Step); Assert.Equal(1,drift.Day); Assert.Equal("state",drift.Reason);
        Assert.Equal("seed",World.CompareReplays(tape,b.CaptureReplay() with { Seed = 8 })!.Reason);
    }
    [Fact]
    public void ReplayingFromLoadedCheckpointUsesItsActualState()
    {
        var a = new World(cat, 75); Advance(a, 12); a.Save(root, "mid", SaveArea.Test);
        var fromSave = World.Load(cat,root,"mid",SaveArea.Test,recordReplay:true);
        fromSave.Apply(Tick); fromSave.Apply(new("player","buy","silk"));
        Assert.Equal(12,fromSave.Replay[0].Day);
        Assert.Null(World.VerifyReplay(cat,fromSave.CaptureReplay()));
    }
    [Fact]
    public void HashIgnoresDictionaryOrderButIncludesCashAndCommands()
    {
        var a = new World(cat, 7); var b = new World(cat, 7);
        b.State.Markets = b.State.Markets.Reverse().ToDictionary(p=>p.Key,p=>p.Value);
        Assert.Equal(a.Hash(), b.Hash());
        b.Apply(new("player","buy","silk")); Assert.NotEqual(a.Hash(), b.Hash());
    }
}
