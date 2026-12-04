using Voyage.Core;

namespace Voyage.Tests;

public sealed class CourierLetterTests
{
    private static FreeVoyage Launch()=>new(WorldResources.DefaultJson(),FreeVoyage.DefaultSeed);
    private static void Sail(FreeVoyage v,string port)
    {
        int days=v.DaysTo(port);
        if(v.Status.Supplies<days)Assert.True(v.Refill(days-v.Status.Supplies).Ok);
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;i<days;i++)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }
    private static FreeVoyage HomeAfterRound()
    {
        var v=Launch();
        Assert.Null(v.CourierLetter);
        foreach(var port in new[]{"tayouan","manila","hoian","macau","nagasaki"})Sail(v,port);
        Assert.Equal(6,v.Visits.Select(x=>x.Port).Distinct().Count());
        Assert.Null(v.CourierLetter); // A private invitation does not appear at the last foreign berth.
        Sail(v,"yuegang");
        return v;
    }

    [Fact]
    public void OptionalSealedLetterCanBeDeclinedOrIgnoredWithoutTouchingTradeOrRoute()
    {
        var v=HomeAfterRound();var w=v.RulesForTest;
        var initial=v.Status;var before=w.Hash();var intel=v.Reports();
        var invitation=Assert.IsType<FreeCourierLetter>(v.CourierLetter);
        Assert.Equal(("invitation","沈照汐","林淺","tayouan"),
            (invitation.Phase,invitation.Sender,invitation.Recipient,invitation.RecipientPort));
        Assert.Equal(v.DaysTo("tayouan")+2,invitation.DaysLeft);
        Assert.True(invitation.CanAccept);
        Assert.True(invitation.CanDecline);
        Assert.True(v.CourierLetterAction("decline"));
        Assert.Equal("declined",v.CourierLetter!.Phase);
        Assert.False(v.CourierLetterAction("decline"));
        Assert.Equal(initial,v.Status);
        Assert.Equal(intel,v.Reports());
        Assert.Equal(before,w.Hash());
        Assert.True(v.Buy("silk",1).Ok);
        Sail(v,"manila");
        Assert.True(v.Sell("silk",1).Ok);
        Assert.False(v.CourierLetterAction("deliver"));
        Sail(v,"yuegang");
        Assert.True(v.CourierLetter!.CanAccept); // The refusal was remembered, not a route lock.
    }

    [Fact]
    public void InclusiveLastDayDeliveryUsesActualTayouanCounterRecordAndReturnTalkRemembersBothWomen()
    {
        var v=HomeAfterRound();
        Assert.True(v.CourierLetterAction("accept"));
        var sealedNote=v.CourierLetter!;
        Assert.Equal("sealed",sealedNote.Phase);
        Assert.False(sealedNote.CanDeliver);
        Assert.Null(sealedNote.WitnessedReceipt);
        Assert.False(v.CourierLetterAction("accept"));
        Assert.Null(v.CourierLetter!.DeliveredDate);
        Sail(v,"tayouan");
        while(v.CourierLetter!.DaysLeft>0)v.Tick();
        Assert.Equal(0,v.CourierLetter!.DaysLeft);
        Assert.True(v.CourierLetter.CanDeliver);

        // Stage an actor at the counter; the actual success still goes through stock, money and ledger.
        var w=v.RulesForTest;var rival=w.State.Ships["ink"];
        rival.Port="tayouan";rival.Path.Clear();rival.Origin=rival.Destination="";
        rival.LegDay=rival.Remaining=rival.Duration=0;
        var paid=w.Apply(new("ink","buy","rice",1));
        Assert.True(paid.Ok);
        var stockAndCash=w.Hash();
        Assert.True(v.CourierLetterAction("deliver"));
        Assert.Equal(stockAndCash,w.Hash());
        var delivered=v.CourierLetter!;
        Assert.Equal("delivered",delivered.Phase);
        Assert.Equal("林淺",delivered.Speaker);
        Assert.Equal(delivered.DueDate,delivered.DeliveredDate);
        var proof=Assert.IsType<FreeCourierReceipt>(delivered.WitnessedReceipt);
        Assert.Equal(("tayouan","墨澗信局","rice",1,false),(proof.Port,proof.Rival,proof.Good,proof.Units,proof.Sold));
        Assert.Contains(w.Ledger,x=>x.Day==proof.Day&&x.Actor=="ink"&&x.Port==proof.Port&&x.Kind=="buy"&&x.Target==proof.Good);
        Assert.False(v.CourierLetterAction("deliver"));
        Assert.False(v.CourierLetterAction("return"));
        Sail(v,"yuegang");
        Assert.True(v.CourierLetter!.CanReturn);
        Assert.True(v.CourierLetterAction("return"));
        Assert.Equal("returned",v.CourierLetter!.Phase);
        Assert.True(v.CourierLetterAction("talk"));
        Assert.Contains("你替我們送",v.LastEvent!.Message);
        Assert.False(v.CourierLetterAction("return"));
    }

    [Fact]
    public void TakingAnotherRouteCanHonestlyMissTheLetterWithoutGivingUpCargoOrUnlockingAnOffshoreReply()
    {
        var v=HomeAfterRound();
        Assert.True(v.Buy("silk",1).Ok);
        Assert.True(v.CourierLetterAction("accept"));
        string due=v.CourierLetter!.DueDate!;
        if(v.Status.Supplies<v.DaysTo("macau"))Assert.True(v.Refill(20).Ok);
        Assert.True(v.SetCourse("macau").Ok);
        Assert.True(v.AtSea);
        Assert.Equal("",v.CourierLetter!.Speaker);
        Assert.False(v.CourierLetterAction("deliver"));
        while(v.AtSea)v.Tick();
        Assert.False(v.CourierLetterAction("deliver"));
        Sail(v,"tayouan");
        Assert.Equal(due,v.CourierLetter!.DueDate);
        Assert.Equal("expired",v.CourierLetter.Phase);
        Assert.False(v.CourierLetter.CanDeliver);
        Assert.Null(v.CourierLetter.WitnessedReceipt);
        Assert.False(v.CourierLetterAction("deliver"));
        Assert.True(v.CourierLetterAction("talk"));
        Assert.Contains("過了約好",v.LastEvent!.Message);
        Assert.Contains(v.Manifest(),x=>x.Id=="silk"&&x.Held==1);
        Assert.True(v.Sell("silk",1).Ok);
    }
}
