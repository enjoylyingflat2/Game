using Voyage.Core;
using Voyage.Data;
using Xunit;

namespace Voyage.Tests;

public sealed class PolicyTests
{
    const string Good = "rice";
    static Quote Report(string port, int day, int ask, int bid, string source = "carrier")
        => new(port, day, source, new Dictionary<string,int> { [Good] = ask },
            new Dictionary<string,int> { [Good] = bid });
    static View AtPort(params Quote[] q) => new("merchant", "origin", "", 0, 10_000, 30,
        new Dictionary<string,int>(),q.ToDictionary(x => x.Port),30);
    [Fact]
    public void UnknownDestinationIsExplorationNotOmniscientProfit()
    {
        var ship = AtPort(Report("origin",4,55,50));
        var p = MerchantPolicy.Choose(ship,new Dictionary<string,int> { ["far"] = 2 },new PilotMemory(),4,1);
        Assert.NotNull(p); Assert.Equal(-1,p.QuoteDay); Assert.Equal("",p.Source);
        Assert.Equal(0L,p.ExpectedUnitMargin); Assert.InRange(p.Units,0,1);
    }
    [Fact]
    public void DeliveredDateAndCarrierDriveTheRouteNotHiddenStock()
    {
        var chart = new Dictionary<string,int> { ["fresh"] = 2, ["old"] = 2 };
        var ship = AtPort(Report("origin",100,100,90),Report("old",1,280,250),
            Report("fresh",100,190,160,"arrived-boat"));
        var p = MerchantPolicy.Choose(ship,chart,new PilotMemory(),100,1);
        Assert.NotNull(p); Assert.Equal("fresh",p.Destination); Assert.Equal("arrived-boat",p.Source);
        Assert.Equal(100,p.QuoteDay);
    }
    [Fact]
    public void AShipDoesNotSpendTheMoneyNeededToReachTheBuyer()
    {
        var ship = AtPort(Report("origin",3,130,100),Report("far",2,1000,999)) with { Cash = 132, Supplies = 0 };
        var p = MerchantPolicy.Choose(ship,new Dictionary<string,int> { ["far"] = 2 },new PilotMemory(),3,1);
        Assert.NotNull(p); Assert.Equal(0,p.Units);
    }
    [Fact]
    public void InTransitOnlyFreshAffordableSubstantialImprovementTriggersDiversion()
    {
        View Sail(int newBid, int sourceDate, int supplies) => new("merchant","","old",4,400,10,
            new Dictionary<string,int> { [Good] = 5 },new[]{Report("old",2,120,100),
                Report("new",sourceDate,160,newBid)}.ToDictionary(q=>q.Port),supplies);
        var routes = new Dictionary<string,int> { ["new"] = 4 };
        Assert.Null(MerchantPolicy.Divert(Sail(125,6,4),routes,5,6));
        Assert.Null(MerchantPolicy.Divert(Sail(130,5,4),routes,5,6));
        Assert.Null(MerchantPolicy.Divert(Sail(130,6,3),routes,5,6));
        Assert.Equal("new",MerchantPolicy.Divert(Sail(130,6,4),routes,5,6));
    }
    [Fact]
    public void IndependentBusinessesUseReceiptsAndSpendOnlyTheirOwnMoney()
    {
        var c = Catalog.Parse(WorldResources.DefaultJson()); var w = new World(c,1628);
        var f = new MerchantFleet(c.Ports.Select(p=>p.Id),w.Actors,1628);
        var before = w.Actors.ToDictionary(id=>id,id=>w.Observe(id).Cash);
        var player = w.Observe("player");
        for (int i=0;i<90;i++) { f.Act(w); Assert.True(w.Apply(new("player","tick")).Ok); }
        var sellers = w.Ledger.Where(e=>e.Kind=="buy").Select(e=>e.Actor).Distinct().ToArray();
        Assert.Equal(c.Companies.Length+4,sellers.Length);
        foreach(var id in sellers)
        {
            var entries = w.Ledger.Where(e=>e.Actor==id);
            Assert.Contains(entries, e=>e.Kind=="sail");
            var expected = before[id]+entries.Sum(e=>e.Kind switch { "sell"=>e.Cents, "buy" or "refill" or "build"=>-e.Cents, _=>0 });
            Assert.Equal(expected,w.Observe(id).Cash);
            Assert.True(expected>=0);
        }
        Assert.Equal(player.Cash,w.Observe("player").Cash);
    }

    [Fact]
    public void ActiveFleetRestartsFromSlotWithItsOwnJournalAndSeed()
    {
        var c = Catalog.Parse(WorldResources.DefaultJson());
        string[] ports = c.Ports.Select(p=>p.Id).ToArray();
        var continuous = new World(c,2781);
        var pilots = new MerchantFleet(ports,continuous.Actors);
        void Day(World w, MerchantFleet f) { f.Act(w); Assert.True(w.Apply(new("player","tick")).Ok); }
        for(int i=0;i<34;i++) Day(continuous,pilots);
        var root = Path.Combine(Path.GetTempPath(),"voyage-pilots-"+Guid.NewGuid().ToString("N"));
        try
        {
            continuous.Save(root,"trade",SaveArea.Test);
            var loaded = World.Load(c,root,"trade",SaveArea.Test);
            var restarted = new MerchantFleet(ports,loaded.Actors);
            for(int i=0;i<30;i++) { Day(continuous,pilots); Day(loaded,restarted); }
            Assert.Equal(continuous.Hash(),loaded.Hash());
        }
        finally { if(Directory.Exists(root)) Directory.Delete(root,true); }
    }

    [Fact]
    public void FleetTapeContainsEveryPersistentDecisionChange()
    {
        var c = Catalog.Parse(WorldResources.DefaultJson());
        var w = new World(c,843,recordReplay:true);
        var f = new MerchantFleet(c.Ports.Select(p=>p.Id),w.Actors);
        for(int i=0;i<3;i++) { f.Act(w); Assert.True(w.Apply(new("player","tick")).Ok); }
        Assert.NotEmpty(w.Ledger);
        Assert.Null(World.VerifyReplay(c,w.CaptureReplay()));
    }
}
