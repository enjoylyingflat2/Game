using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeBerthBackupTests
{
    private static string Json=>WorldResources.DefaultJson();

    private static void Arrive(FreeVoyage v,string port)
    {
        Assert.True(v.SetCourse(port).Ok);
        for(var i=0;v.AtSea&&i<60;i++)v.Tick();
        Assert.Equal(port,v.Status.Port);
    }

    [Fact]
    public async Task CapturesActualArrivalAndNeverReplacesManualSave()
    {
        var v=new FreeVoyage(Json,217);
        var path=Path.Combine(Path.GetTempPath(),"voyage-berth-"+Guid.NewGuid().ToString("N"));
        try
        {
            var manual=v.Status;
            v.SaveAtDock(path);
            Assert.False(FreeVoyage.HasBerthBackup(path));
            Arrive(v,"tayouan");
            var before=v.Status;
            var writing=v.QueueBerthBackup(path);
            Assert.True(v.Refill(5).Ok);
            await writing;
            Assert.True(FreeVoyage.HasBerthBackup(path));
            Assert.Equal(before,FreeVoyage.LoadBerthBackup(Json,path).Status);
            Assert.Equal(manual,FreeVoyage.LoadDockSave(Json,path).Status);
            File.WriteAllText(Path.Combine(path,"free-voyage","slot-berth-backup.json"),"damaged");
            Assert.Throws<InvalidDataException>(()=>FreeVoyage.LoadBerthBackup(Json,path));
            Assert.Equal(manual,FreeVoyage.LoadDockSave(Json,path).Status);
            Assert.True(v.SetCourse("yuegang").Ok);
            Assert.Throws<InvalidOperationException>(()=>{_=v.QueueBerthBackup(path);});
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
    }

    [Fact]
    public async Task QueuedArrivalsPublishInOrderAndAreIndependentOfFreshOpening()
    {
        var v=new FreeVoyage(Json,111);
        var path=Path.Combine(Path.GetTempPath(),"voyage-multiberth-"+Guid.NewGuid().ToString("N"));
        try
        {
            Arrive(v,"tayouan");
            var first=v.QueueBerthBackup(path);
            Arrive(v,"yuegang");
            var second=v.QueueBerthBackup(path);
            var fresh=new FreeVoyage(Json,455);
            Assert.NotEqual(fresh.Status.Day,v.Status.Day);
            await Task.WhenAll(first,second);
            Assert.Equal(v.Status,FreeVoyage.LoadBerthBackup(Json,path).Status);
            Assert.False(FreeVoyage.HasDockSave(path));
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
    }
}
