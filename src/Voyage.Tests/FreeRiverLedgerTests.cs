using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeRiverLedgerTests
{
    private static string Json=>WorldResources.DefaultJson();
    private static void Sail(FreeVoyage v,string port)
    {
        int needs=v.DaysTo(port)+4-v.Status.Supplies;
        if(needs>0)Assert.True(v.Refill(needs).Ok);
        Assert.True(v.SetCourse(port).Ok);
        for(int remaining=120;v.AtSea&&remaining>0;remaining--)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    [Theory]
    [InlineData("near","sugar","macau")]
    [InlineData("far","agarwood","manila")]
    public void ChoiceUsesRealTradeAndRoundTrips(string route,string good,string nextPort)
    {
        string root=Path.Combine(Path.GetTempPath(),"voyage-river-"+Guid.NewGuid().ToString("N"));
        try
        {
            var v=new FreeVoyage(Json);
            Assert.False(v.RiverLedgerAction(route));
            Sail(v,"hoian");
            var pitch=v.RiverLedger!;
            Assert.Equal("pitch",pitch.Phase);
            var choice=Assert.Single(pitch.Routes,r=>r.Id==route);
            Assert.Equal(v.DaysTo(nextPort),choice.Days);
            Assert.Equal(v.TradePreview(good,3).BuyCents,choice.AskCents);
            var decisionState=v.Status;
            Assert.True(v.RiverLedgerAction(route));
            Assert.Equal(decisionState,v.Status);
            Assert.False(v.RiverLedgerAction(route=="near"?"far":"near"));
            Assert.False(v.Buy(good,500).Ok);
            Assert.Equal(0,v.RiverLedger!.Loaded);
            var load=v.Buy(good,3);
            Assert.True(load.Ok);
            Assert.Equal(3,v.RiverLedger!.Loaded);
            Sail(v,nextPort);
            v.SaveAtDock(root);
            var reopened=FreeVoyage.LoadDockSave(Json,root);
            Assert.Equal(v.Status,reopened.Status);
            Assert.Equal(3,reopened.RiverLedger!.Loaded);
            var before=reopened.Status.Cash;
            var sale=reopened.Sell(good,3);
            Assert.True(sale.Ok);
            Assert.Equal(before+sale.Cents,reopened.Status.Cash);
            Assert.Equal(("finished",3,load.Cents,sale.Cents),(reopened.RiverLedger!.Phase,reopened.RiverLedger!.Sold,
                reopened.RiverLedger!.PaidCents,reopened.RiverLedger!.ReceivedCents));
            reopened.SaveAtDock(root);
            Assert.Equal("finished",FreeVoyage.LoadDockSave(Json,root).RiverLedger!.Phase);
        }
        finally { if(Directory.Exists(root))Directory.Delete(root,true); }
    }

    [Fact]
    public void CargoBoughtBeforeAgreementAndWrongPortSaleDoNotFinishTheTrip()
    {
        var v=new FreeVoyage(Json);
        Sail(v,"hoian");
        Assert.True(v.Buy("sugar",1).Ok);
        Assert.True(v.RiverLedgerAction("near"));
        Assert.Equal(0,v.RiverLedger!.Loaded);
        Assert.True(v.Buy("sugar",3).Ok);
        Sail(v,"yuegang");
        Assert.True(v.Sell("sugar",4).Ok);
        Assert.Equal((0,0),(v.RiverLedger!.Loaded,v.RiverLedger!.Sold));
        var before=v.Status;
        Assert.True(v.RiverLedgerAction("drop"));
        Assert.Equal(before,v.Status);
        Assert.NotEqual("active",v.RiverLedger?.Phase);
    }
}
