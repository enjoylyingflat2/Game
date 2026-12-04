using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeManilaDispatchTests
{
    private static string Json=>WorldResources.DefaultJson();

    private static void Arrive(FreeVoyage v,string port)
    {
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;v.AtSea&&i<80;i++)
        {
            if(v.TideChoice!=null)Assert.True(v.FinishTideWatch("direct"));
            else v.Tick();
        }
        Assert.Equal(port,v.Status.Port);
    }

    private static (FreeVoyage Voyage,FreeManilaLead Lead) Meeting()
    {
        for(int seed=1628;seed<1640;seed++)
        {
            var v=new FreeVoyage(Json,seed);
            Assert.Empty(v.ManilaLeads());
            Assert.False(v.AcceptManilaDispatch("coast1"));
            Arrive(v,"manila");
            for(int d=0;d<20;d++)
            {
                if(v.ManilaLeads().FirstOrDefault(x=>x.Margin>=0&&x.EnoughFood) is {} lead)return (v,lead);
                v.Tick();
            }
        }
        throw new InvalidOperationException("找不到來自自然船隊的平手或可提前快信。");
    }

    [Fact]
    public void RealDispatchPaysOnlyOnRealEarlyOrSameDayDockAndReplays()
    {
        var (v,lead)=Meeting();
        Assert.Contains(v.RulesForTest.Ledger,e=>e.Kind=="sail"&&e.Actor==lead.Vessel&&e.Port=="manila"&&
            e.Target==lead.Port&&e.Day==lead.Departed&&e.Day+e.Units==lead.Due);
        var start=v.Status;
        Assert.True(v.AcceptManilaDispatch(lead.Vessel));
        Assert.Equal(start with {Cash=start.Cash-FreeVoyage.ManilaDeposit},v.Status);
        Assert.Contains(v.CaptainBrief(),x=>x.Activity=="manila-packet"&&x.Port==lead.Port);
        Assert.False(v.AcceptManilaDispatch(lead.Vessel));
        Arrive(v,lead.Port);
        Assert.Equal("delivered",v.ManilaDispatch?.Stage);
        Assert.True(v.Status.Day<=lead.Due);
        Assert.Equal(start.Cash-FreeVoyage.ManilaDeposit+FreeVoyage.ManilaReceipt,v.Status.Cash);
        string root=Path.Combine(Path.GetTempPath(),"voyage-dispatch-"+Guid.NewGuid().ToString("N"));
        try
        {
            v.SaveAtDock(root);
            var reopened=FreeVoyage.LoadDockSave(Json,root);
            Assert.Equal(v.Status,reopened.Status);
            Assert.Equal(v.ManilaDispatch,reopened.ManilaDispatch);
            Assert.False(reopened.AcceptManilaDispatch(lead.Vessel));
        }
        finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }

    [Fact]
    public void WaitingPastRealDepartureWindowLosesOnlyTheDeposit()
    {
        var (v,lead)=Meeting();
        var before=v.Status;
        Assert.True(v.AcceptManilaDispatch(lead.Vessel));
        while(v.Status.Day<=lead.Due)v.Tick();
        Assert.Equal("missed",v.ManilaDispatch?.Stage);
        Assert.Equal(before.Cash-FreeVoyage.ManilaDeposit,v.Status.Cash);
        Assert.Equal(before.Cargo,v.Status.Cargo);
        Assert.True(v.Status.Day>lead.Due);
        Assert.Empty(v.ManilaLeads());
    }
}
