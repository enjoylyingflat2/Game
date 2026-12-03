using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeSurveyTests:IDisposable
{
    private readonly string save=Path.Combine(Path.GetTempPath(),"voyage-survey-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();

    public void Dispose(){if(Directory.Exists(save))Directory.Delete(save,true);}

    [Fact]
    public void WatchingOneDayConsumesSuppliesWhileActualShipStaysThenSavesMark()
    {
        var v=new FreeVoyage(Json,FreeVoyage.DefaultSeed);
        Assert.Null(v.VisibleSurvey);
        Assert.False(v.SurveyWhileAfloat("white-reef"));
        Assert.True(v.SetCourse("tayouan").Ok);
        int sailingDays=v.Status.Remaining;
        int departure=v.Status.Day;
        Assert.True(sailingDays>=3);
        Assert.Null(v.VisibleSurvey);
        while(v.AtSea&&v.VisibleSurvey==null)v.Tick();
        var spot=Assert.IsType<FreeSurveySpot>(v.VisibleSurvey);
        Assert.Equal("white-reef",spot.Id);
        var before=v.Status;
        var ship=v.Ships(0).Single(x=>x.Player);
        Assert.False(v.SurveyWhileAfloat("two-hills"));
        Assert.Equal(before,v.Status);
        Assert.True(v.SurveyWhileAfloat(spot.Id));
        Assert.False(v.SurveyWhileAfloat(spot.Id));
        Assert.Equal(before.Day+1,v.Status.Day);
        Assert.Equal(before.Supplies-1,v.Status.Supplies);
        Assert.Equal(before.Remaining,v.Status.Remaining);
        Assert.Equal(before.Cash,v.Status.Cash);
        Assert.Equal(before.Cargo,v.Status.Cargo);
        Assert.Equal(before.Destination,v.Status.Destination);
        Assert.Equal(ship,v.Ships(0).Single(x=>x.Player));
        while(v.AtSea)v.Tick();
        Assert.Equal("tayouan",v.Status.Port);
        Assert.Equal(sailingDays+1,v.Status.Day-departure);
        var known=Assert.Single(v.Surveyed);
        Assert.Equal(spot,known.Spot);
        v.SaveAtDock(save);
        var after=FreeVoyage.LoadDockSave(Json,save);
        Assert.Equal(v.Status,after.Status);
        Assert.Equal(v.RulesForTest.Hash(),after.RulesForTest.Hash());
        Assert.Equal(v.Surveyed.ToArray(),after.Surveyed.ToArray());
        Assert.Equal(v.Reports(),after.Reports());
    }

    [Fact]
    public void SailingPastVisibleCoastWithoutLookingDoesNotChangeDestinationTimeOrStock()
    {
        var v=new FreeVoyage(Json,FreeVoyage.DefaultSeed);
        var start=v.Status;
        Assert.True(v.SetCourse("tayouan").Ok);
        int sailingDays=v.Status.Remaining;
        bool passed=false;
        while(v.AtSea)
        {
            v.Tick();
            passed|=v.VisibleSurvey!=null;
        }
        Assert.True(passed);
        Assert.Empty(v.Surveyed);
        Assert.Equal(start.Day+sailingDays,v.Status.Day);
        Assert.Equal(start.Supplies-sailingDays,v.Status.Supplies);
        Assert.Equal(start.Cash,v.Status.Cash);
    }
}
