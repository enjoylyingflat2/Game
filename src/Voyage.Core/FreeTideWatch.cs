namespace Voyage.Core;

public sealed record FreeTideIncident(string Course,string CourseName,int DirectDays,string Shelter,string ShelterName,
    int ShelterDays,int OnwardDays,string WetGood,string WetGoodName,int Supplies,string? DueDate,int? DueDays);

public sealed partial class FreeVoyage
{
    private sealed record TideBook(bool Prepared=false,int? EncounterDay=null,FreeTideIncident? Pending=null,string Choice="");
    private TideBook tideBook=new();

    public FreeTideIncident? TideChoice=>tideBook.Pending;
    public string TidePhase=>tideBook.Choice.Length>0?tideBook.Choice:tideBook.Pending!=null?"pending":
        tideBook.Prepared?"prepared":"";
    public bool CanPrepareTide=>LinAboard&&!AtSea&&!tideBook.Prepared&&world.Observe(Player).Cargo.Values.Any(n=>n>0);

    public bool PrepareTideWatch()
    {
        if(!CanPrepareTide)return false;
        tideBook=new(Prepared:true);
        RememberDockStep("tide-watch","prepare");
        Note("tide-watch","林淺拿起潮旗。「只看這一回。要是霧封了航道，慢一點也許能保住貨。」");
        return true;
    }

    private void MaybeTideWatch()
    {
        if(!tideBook.Prepared||tideBook.EncounterDay!=null||!AtSea||LastEncounter?.NeedsDecision==true)return;
        var ship=world.State.Ships[Player];
        if(ship.Duration<5||ship.Duration-ship.Remaining<2||ship.Remaining<2)return;
        string? one=ship.Cargo.Where(p=>p.Value>0)
            .OrderByDescending(p=>p.Value).ThenBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>p.Key).FirstOrDefault();
        if(one==null)return;
        var refuge=ports.Keys.Where(p=>p!=ship.Destination)
            .Select(p=>(Id:p,Shelter:DaysTo(p), Onward:world.TravelDays(p,ship.Destination)))
            .Where(route=>route.Shelter>0&&route.Shelter<=ship.Supplies&&route.Onward>0&&
                route.Shelter+route.Onward>ship.Remaining)
            .OrderBy(x=>x.Shelter+x.Onward).ThenBy(x=>x.Shelter)
            .ThenBy(x=>x.Id,StringComparer.Ordinal).FirstOrDefault();
        // Only show a fair alternative: the ship can reach the lee with the food at hand.
        if(refuge.Id==null)return;
        var relevant=Offers().FirstOrDefault(o=>o.Port==ship.Destination&&o.DaysLeft>=0&&o.Held>=o.Units);
        var incident=new FreeTideIncident(ship.Destination,PortName(ship.Destination),ship.Remaining,refuge.Id,
            PortName(refuge.Id),refuge.Shelter,refuge.Onward,one,CargoName(one),ship.Supplies,
            relevant?.DueDate,relevant?.DaysLeft);
        tideBook=new(Prepared:true,EncounterDay:world.Day,Pending:incident);
        Note("tide-event","霧潮逼近。林淺等你決定先靠避風港，還是丟掉一件進水貨照原定時間航行。");
    }

    public bool FinishTideWatch(string choice)
    {
        if(tideBook.Pending is not {} scene||!AtSea)return false;
        Outcome result;
        if(choice=="direct")
            result=world.Apply(new(Player,"discard-wet",scene.WetGood,1));
        else if(choice=="shelter")
            result=world.Apply(new(Player,"reroute",scene.Shelter));
        else return false;
        if(!result.Ok)return false;
        PreserveRiverLot();
        RememberDockStep("tide-watch",choice);
        tideBook=tideBook with { Pending=null,Choice=choice };
        Note("tide-choice",choice=="direct"
            ?$"清出進水的 {scene.WetGoodName} 1 件。船仍按原路往{scene.CourseName}，時日未改。"
            :$"先靠{scene.ShelterName}避霧；貨全在。待停泊後再決定要不要續走{scene.CourseName}。");
        return true;
    }
}
