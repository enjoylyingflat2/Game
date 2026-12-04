using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeCaptainBriefTests
{
    private const int Seed=1628;
    private static string Json=>WorldResources.DefaultJson();

    [Fact]
    public void ReadingDoesNotObtainRemotePricesOrChangeTheGame()
    {
        var v=new FreeVoyage(Json,Seed);
        var player=v.RulesForTest.State.Ships["player"];
        foreach(var port in player.Known.Keys.Where(key=>key!=v.Status.Port).ToArray())player.Known.Remove(port);
        var before=v.Status;
        string hash=v.RulesForTest.Hash();
        var place=Assert.Single(v.CaptainBrief());
        Assert.Equal("explore",place.Activity);
        Assert.NotEqual(before.Port,place.Port);
        Assert.DoesNotContain(v.Visits,visit=>visit.Port==place.Port);
        Assert.False(place.CanPreviewMarket);
        Assert.Equal(before,v.Status);
        Assert.Equal(hash,v.RulesForTest.Hash());
        Assert.Empty(v.Reports());
    }

    [Fact]
    public void ActiveMessageComesFirstAndNeedsNoCommitmentToRead()
    {
        var v=new FreeVoyage(Json,Seed);
        Assert.True(v.CourierLetterAction("ask-route"));
        Assert.True(v.CourierLetterAction("accept"));
        var before=v.Status;
        string hash=v.RulesForTest.Hash();
        var brief=v.CaptainBrief();
        Assert.InRange(brief.Length,1,2);
        Assert.Equal("message",brief[0].Activity);
        Assert.Equal("tayouan",brief[0].Port);
        Assert.Contains(v.CourierLetter!.DueDate!,brief[0].Detail);
        Assert.False(brief[0].CanPreviewMarket);
        Assert.Equal(before,v.Status);
        Assert.Equal(hash,v.RulesForTest.Hash());
    }
}
