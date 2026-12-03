using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeDockCourierTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"voyage-dock-courier-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
    private static void Sail(FreeVoyage voyage,string port)
    {
        int days=voyage.DaysTo(port);
        if(voyage.Status.Supplies<days)Assert.True(voyage.Refill(days-voyage.Status.Supplies).Ok);
        Assert.True(voyage.SetCourse(port).Ok);
        for(int i=0;i<days;i++)voyage.Tick();
        Assert.Equal(port,voyage.Status.Port);
    }
    private static FreeVoyage Home(int minimumDay)
    {
        var v=new FreeVoyage(Json);
        foreach(string port in new[]{"tayouan","manila","hoian","macau","nagasaki","yuegang"})Sail(v,port);
        while(v.Status.Day<minimumDay)v.Tick();
        Assert.Equal(6,v.Visits.Select(x=>x.Port).Distinct().Count());
        Assert.True(v.CourierLetter!.CanAccept);
        return v;
    }
    private FreeVoyage SaveAndResume(FreeVoyage v)
    {
        v.SaveAtDock(root);
        var next=FreeVoyage.LoadDockSave(Json,root);
        Assert.Equal(v.RulesForTest.Hash(),next.RulesForTest.Hash());
        Assert.Equal(v.Status,next.Status);
        Assert.Equal(v.CourierLetter,next.CourierLetter);
        Assert.Equal(v.Reports(),next.Reports());
        Assert.Equal(v.Offers(),next.Offers());
        Assert.Equal(v.Manifest(),next.Manifest());
        Assert.Equal(v.LastEvent,next.LastEvent);
        Assert.Equal(v.Visits.ToArray(),next.Visits.ToArray());
        return next;
    }

    [Fact]
    public void LongTripReopensSealedLetterRemainsFoggedAndCanDeliverOnceOnInclusiveDeadline()
    {
        var a=Home(243);
        Assert.True(a.CourierLetterAction("decline"));
        Assert.True(a.CourierLetterAction("accept"));
        var b=SaveAndResume(a);
        Assert.True(b.Status.Day>=243);
        Assert.Equal("sealed",b.CourierLetter!.Phase);
        Assert.Null(b.CourierLetter.WitnessedReceipt);
        Assert.Null(b.CourierLetter.DeliveredDate);
        Assert.Throws<UnauthorizedAccessException>(()=>b.RulesForTest.ReadLiveStock("player","tayouan","silk"));
        Assert.DoesNotContain(b.Offers(),o=>o.LocalMarketCents.HasValue&&o.Port!="yuegang");
        var acceptedDue=b.CourierLetter.DueDate;
        Sail(b,"tayouan");
        while(b.CourierLetter!.DaysLeft>0)b.Tick();
        Assert.True(b.CourierLetter!.CanDeliver);
        Assert.True(b.CourierLetterAction("deliver"));
        Assert.Equal(acceptedDue,b.CourierLetter!.DeliveredDate);
        Assert.False(b.CourierLetterAction("deliver"));

        var c=SaveAndResume(b);
        Assert.False(c.CourierLetterAction("deliver"));
        Sail(c,"yuegang");
        Assert.True(c.CourierLetterAction("return"));
        Assert.Equal("returned",c.CourierLetter!.Phase);
        var d=SaveAndResume(c);
        Assert.False(d.CourierLetterAction("return"));
        Assert.True(d.CourierLetterAction("talk"));
        Assert.Contains("你替我們送",d.LastEvent!.Message);
        Assert.Equal(acceptedDue,d.CourierLetter!.DueDate);
    }

    [Fact]
    public void MissedDeadlineDoesNotReopenAfterResumeOrCreateUnheardReply()
    {
        var a=Home(0);
        Assert.True(a.CourierLetterAction("accept"));
        while(a.CourierLetter!.DaysLeft>=0)a.Tick();
        Sail(a,"tayouan");
        Assert.Equal("expired",a.CourierLetter!.Phase);
        Assert.True(a.CourierLetterAction("talk"));
        var b=SaveAndResume(a);
        Assert.NotNull(b.CourierLetter!.DueDate);
        Assert.True(b.CourierLetter.DaysLeft<0);
        Assert.Null(b.CourierLetter.WitnessedReceipt);
        Assert.False(b.CourierLetterAction("deliver"));
        Assert.False(b.CourierLetterAction("return"));
        Assert.Contains("過了約好",b.LastEvent!.Message);
    }

    [Fact]
    public void RecruitAfterReturnedWordOnlyCanCompareDatedPlayerPapersAndSurvivesResume()
    {
        var v=Home(0);
        Assert.False(v.RecruitLin());
        Assert.True(v.CourierLetterAction("accept"));
        Sail(v,"tayouan");
        Assert.True(v.CourierLetterAction("deliver"));
        Assert.False(v.RecruitLin());
        Sail(v,"yuegang");
        Assert.True(v.CourierLetterAction("return"));
        Assert.False(v.RecruitLin());
        Sail(v,"tayouan");
        var before=v.Status;
        Assert.True(v.LinCanBoard&&v.RecruitLin());
        Assert.False(v.RecruitLin());
        Assert.Equal(before,v.Status);
        Assert.Null(v.LinRoute("deerskin"));
        Assert.True(v.Buy("deerskin",2).Ok);
        var known=v.Reports();
        var afterTrade=v.Status;
        var route=Assert.IsType<FreeCrewRoute>(v.LinRoute("deerskin"));
        var copy=Assert.Single(known.Where(q=>q.Port==route.Port&&q.Good==route.Good));
        Assert.Equal(copy.Source,route.Source);
        Assert.Equal(route.ReportAgeAtArrival,v.Status.Day-copy.Day+v.DaysTo(route.Port));
        Assert.Equal(2L*copy.BidCents,route.EstimateCents);
        Assert.Equal(route.EstimateCents-route.SupplyCents,route.EstimateAfterSupplyCents);
        Assert.Equal(afterTrade,v.Status);
        Assert.Equal(known,v.Reports());
        var restored=SaveAndResume(v);
        Assert.True(restored.LinAboard);
        Assert.False(restored.LinCanBoard);
        Assert.Equal(v.LinRoute("deerskin"),restored.LinRoute("deerskin"));
    }
}
