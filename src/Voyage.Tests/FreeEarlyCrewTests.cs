using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeEarlyCrewTests
{
    [Fact]
    public void DeliberateEarlyReferralCanBoardWithoutARepeatCrossing()
    {
        string json=WorldResources.DefaultJson();
        var v=new FreeVoyage(json);
        Assert.True(v.CourierLetterAction("ask-route"));
        Assert.True(v.CourierLetterAction("accept"));
        Assert.False(v.RecruitLin());
        Assert.True(v.SetCourse("tayouan").Ok);
        for (int steps=120;v.AtSea&&steps>0;steps--)v.Tick();
        Assert.Equal("tayouan",v.Status.Port);
        Assert.False(v.RecruitLin());
        Assert.True(v.CourierLetterAction("deliver"));
        var before=v.Status;
        Assert.True(v.LinHasInvitation);
        Assert.Contains(v.CaptainBrief(),card=>card.Activity=="invite-lin"&&card.Port=="tayouan");
        Assert.Equal(before,v.Status);
        Assert.True(v.RecruitLin());
        Assert.DoesNotContain(v.CaptainBrief(),card=>card.Activity=="invite-lin");
        Assert.Equal(before,v.Status);
        Assert.True(v.LinAboard);
        Assert.Equal("delivered",v.CourierLetter!.Phase);
        string path=Path.Combine(Path.GetTempPath(),"voyage-early-crew-"+Guid.NewGuid().ToString("N"));
        try
        {
            v.SaveAtDock(path);
            var loaded=FreeVoyage.LoadDockSave(json,path);
            Assert.True(loaded.LinAboard);
            Assert.Equal("delivered",loaded.CourierLetter!.Phase);
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
    }
}
