using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeNorthChartTests:IDisposable
{
    private readonly string save=Path.Combine(Path.GetTempPath(),"voyage-north-chart-"+Guid.NewGuid().ToString("N"));
    private static string Json=>WorldResources.DefaultJson();
    public void Dispose(){if(Directory.Exists(save))Directory.Delete(save,true);}

    private static void Sail(FreeVoyage v,string port,string? record=null)
    {
        int days=v.DaysTo(port);
        if(v.Status.Supplies<days+1)Assert.True(v.Refill(days+1-v.Status.Supplies).Ok);
        Assert.True(v.SetCourse(port).Ok);
        for(int i=0;i<days+2&&v.AtSea;i++)
        {
            if(record!=null&&v.VisibleSurvey?.Id==record)
            {
                Assert.True(v.SurveyWhileAfloat(record));
                record=null;
            }
            else v.Tick();
        }
        Assert.Null(record);
        Assert.Equal(port,v.Status.Port);
    }

    [Theory]
    [InlineData("leave","kept")]
    [InlineData("carry","carried")]
    public void TwoPersonallySeenMarksCanFinishAtEitherRealHarborAndSurviveReload(string first,string phase)
    {
        var v=new FreeVoyage(Json,FreeVoyage.DefaultSeed);
        Assert.Null(v.NorthChart);
        Assert.False(v.NorthChartAction(first));
        Sail(v,"tayouan","white-reef");
        Sail(v,"nagasaki","two-hills");
        Assert.Equal(2,v.Surveyed.Count);
        Assert.Equal("invitation",v.NorthChart!.Phase);
        var same=v.Status;
        Assert.True(v.NorthChartAction(first));
        Assert.False(v.NorthChartAction(first));
        Assert.False(v.NorthChartAction(first=="leave"?"carry":"leave"));
        Assert.False(v.NorthChartAction("relay"));
        Assert.Equal(same,v.Status);
        v.SaveAtDock(save);
        v=FreeVoyage.LoadDockSave(Json,save);
        Assert.Equal(phase,v.NorthChartProgress);
        Sail(v,"yuegang");
        if(first=="carry")
        {
            var atHome=v.Status;
            Assert.True(v.NorthChart!.CanRelay);
            Assert.True(v.NorthChartAction("relay"));
            Assert.False(v.NorthChartAction("relay"));
            Assert.Equal(atHome,v.Status);
            Assert.Equal("returned",v.NorthChartProgress);
        }
        else
        {
            Assert.Null(v.NorthChart);
            Assert.False(v.NorthChartAction("relay"));
        }
        v.SaveAtDock(save);
        var loaded=FreeVoyage.LoadDockSave(Json,save);
        Assert.Equal(v.NorthChartProgress,loaded.NorthChartProgress);
        Assert.Equal(v.Status,loaded.Status);
        Assert.Equal(v.RulesForTest.Hash(),loaded.RulesForTest.Hash());
    }

    [Fact]
    public void PassingWithoutTakingObservationsDoesNotGenerateHistoricallyFalseMarks()
    {
        var v=new FreeVoyage(Json);
        Sail(v,"tayouan");
        Sail(v,"nagasaki");
        Assert.Equal("clue",v.NorthChart!.Phase);
        Assert.False(v.NorthChartAction("leave"));
        Assert.False(v.NorthChartAction("carry"));
        Assert.Empty(v.Surveyed);
    }
}
