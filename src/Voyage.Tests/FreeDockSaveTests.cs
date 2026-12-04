using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeDockSaveTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"voyage-free-dock-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();
    private string Slot=>Path.Combine(root,"free-voyage","slot-dock.json");
    private static FreeVoyage Launch()=>new(Json,FreeVoyage.DefaultSeed);
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
    private static void Sail(FreeVoyage v,string port)
    {
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;i<120&&v.AtSea;i++)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    private static void SameTrip(FreeVoyage a,FreeVoyage b)
    {
        Assert.Equal(a.RulesForTest.Hash(),b.RulesForTest.Hash());
        Assert.Equal(a.Status,b.Status);
        Assert.Equal(a.Visits.ToArray(),b.Visits.ToArray());
        Assert.Equal(a.Market(),b.Market());
        Assert.Equal(a.Manifest(),b.Manifest());
        Assert.Equal(a.Reports(),b.Reports());
        Assert.Equal(a.Offers(),b.Offers());
        Assert.Equal(a.Offer,b.Offer);
        Assert.Equal(a.LastOfferResult,b.LastOfferResult);
        Assert.Equal(a.LastEvent,b.LastEvent);
        Assert.Equal(a.Ships(.25),b.Ships(.25));
        Assert.Equal(a.ActiveCourse(.25),b.ActiveCourse(.25));
        Assert.Equal(a.YuegangDepartures(),b.YuegangDepartures());
    }

    [Fact]
    public void ReopensSettledRealCargoAndVisitsThenSubsequentTurnKeepsWorldAndBooksIdentical()
    {
        var a=Launch();
        Assert.False(FreeVoyage.HasDockSave(root));
        var start=Assert.IsType<FreeBuyerOffer>(a.Offer);
        Assert.True(a.Buy(start.Good,start.Units).Ok);
        Sail(a,start.Port);
        Assert.True(a.DeliverOffer().Ok);
        Assert.Contains("實收",a.LastOfferResult);
        Assert.True(a.Buy("sugar",2).Ok);
        Assert.True(a.Refill(8).Ok);
        Assert.True(a.SelectOffer("coast4"));
        a.SaveAtDock(root);
        Assert.True(FreeVoyage.HasDockSave(root));

        var b=FreeVoyage.LoadDockSave(Json,root);
        SameTrip(a,b);
        foreach(var v in new[]{a,b})Assert.True(v.SetCourse("manila").Ok);
        for(int i=0;i<2;i++){a.Tick();b.Tick();SameTrip(a,b);}
        foreach(var v in new[]{a,b})Assert.True(v.SetCourse("macau").Ok);
        SameTrip(a,b);
        for(int i=0;i<120&&a.AtSea;i++){a.Tick();b.Tick();SameTrip(a,b);}
        Assert.Equal("macau",b.Status.Port);
        b.SaveAtDock(root); // Loading retains earlier inputs; a later save is still the entire trip.
        SameTrip(a,FreeVoyage.LoadDockSave(Json,root));
    }

    [Fact]
    public void StaleCopiedPaperAndRemoteFogSurviveReloadWithoutBorrowingWorldsNewOffer()
    {
        var a=Launch();
        while(a.Status.Day<=14)a.Tick();
        Assert.True(a.SelectOffer("coast2"));
        Assert.Equal("expired",a.Offer!.State);
        Assert.Equal("silk",a.Offer.Good);
        Assert.Equal("sugar",a.RulesForTest.CoastalOffer!.Good);
        Assert.Equal("offer-closed",a.DeliverOffer().Reason);
        a.SaveAtDock(root);

        var b=FreeVoyage.LoadDockSave(Json,root);
        SameTrip(a,b);
        Assert.Equal("silk",b.Offer!.Good);
        Assert.False(b.Offer.CanDeliver);
        Assert.Null(b.Offer.LocalMarketCents);
        Assert.DoesNotContain(b.Offers(),o=>o.BuyerId=="coast2"&&o.Good=="sugar");
        Assert.Throws<UnauthorizedAccessException>(()=>b.RulesForTest.ReadLiveStock("player","manila","silk"));
    }

    [Fact]
    public void IncompleteAndCorruptWritesAndSavingAfloatLeavePriorDockSlotUntouched()
    {
        var v=Launch();v.SaveAtDock(root);
        var old=File.ReadAllBytes(Slot);
        v.Tick();
        Assert.Throws<IOException>(()=>v.SaveDockAtomic(root,_=>throw new IOException("斷寫")));
        Assert.Throws<InvalidDataException>(()=>v.SaveDockAtomic(root,p=>File.WriteAllText(p,"{}")));
        Assert.Equal(old,File.ReadAllBytes(Slot));
        Assert.Equal(8,FreeVoyage.LoadDockSave(Json,root).Status.Day);
        Assert.True(v.SetCourse("tayouan").Ok);
        Assert.Throws<InvalidOperationException>(()=>v.SaveAtDock(root));
        Assert.Equal(old,File.ReadAllBytes(Slot));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Slot)!,"*.tmp"));
    }

    [Fact]
    public void MismatchedCatalogOrTamperedPublishedFileCannotBeUsedOrDeletedByLoad()
    {
        var v=Launch();v.SaveAtDock(root);
        var old=File.ReadAllBytes(Slot);
        Assert.Throws<InvalidDataException>(()=>FreeVoyage.LoadDockSave(Json+"\n",root));
        Assert.Equal(old,File.ReadAllBytes(Slot));
        var data=File.ReadAllText(Slot).Replace("\"Seed\":1628","\"Seed\":1629",StringComparison.Ordinal);
        Assert.Contains("\"Seed\":1629",data);
        File.WriteAllText(Slot,data);
        Assert.Throws<InvalidDataException>(()=>FreeVoyage.LoadDockSave(Json,root));
        Assert.Equal(data,File.ReadAllText(Slot));
    }
}
