namespace Voyage.Core;

public sealed record FreeManilaLead(string Vessel,string Name,string Port,string PortName,
    int Departed,string DepartureDate,int Due,string DueDate,int Eta,int Margin,bool EnoughFood);
public sealed record FreeManilaDispatch(string Stage,FreeManilaLead? Lead,int ResolvedDay=0);
public sealed partial class FreeVoyage
{
    public const int ManilaDeposit=50,ManilaReceipt=450;
    private FreeManilaDispatch? manilaRun;
    public FreeManilaDispatch? ManilaDispatch=>manilaRun;

    private IEnumerable<Entry> RecentEntries(int day)
    {
        var ledger=world.Ledger;
        for(int i=ledger.Count-1;i>=0&&ledger[i].Day>=day;i--)yield return ledger[i];
    }

    public string[] ManilaLocalBook()
    {
        if(world.Observe(Player).Port!="manila")return [];
        return RecentEntries(world.Day-4)
            .Where(e=>e.Port=="manila"&&(e.Kind is "buy" or "sell" or "offer-sale")&&e.Units>0)
            .Take(3)
            .Select(e=>$"{OfferDate(e.Day)}　{Name(e.Actor)}"+
                (e.Kind=="buy"?"買進":e.Kind=="sell"?"賣出":"交船單")+
                $" {CargoName(e.Target)} {e.Units} 件。")
            .ToArray();
    }

    public FreeManilaLead[] ManilaLeads()
    {
        var self=world.Observe(Player);
        if(self.Port!="manila"||manilaRun!=null)return [];
        // The clerk can show real public departure records from this quay. Only reports dated at or before today
        // and an announced next port are shown. No goods, live remote price, future action or RNG is revealed.
        return RecentEntries(world.Day-5)
            .Where(e=>e.Port=="manila"&&e.Actor!=Player&&e.Kind=="sail"&&e.Units>0&&
                e.Day+e.Units>=world.Day&&ports.ContainsKey(e.Target))
            .GroupBy(e=>e.Actor,StringComparer.Ordinal).Select(group=>group.First())
            .Select(e=>{
                var days=world.TravelDays("manila",e.Target);
                return new FreeManilaLead(e.Actor,Name(e.Actor),e.Target,PortName(e.Target),e.Day,OfferDate(e.Day),
                    e.Day+e.Units,OfferDate(e.Day+e.Units),days,e.Day+e.Units-world.Day-days,self.Supplies>=days);
            })
            .OrderByDescending(e=>e.Margin).ThenBy(e=>e.Eta).ThenBy(e=>e.Vessel,StringComparer.Ordinal)
            .GroupBy(e=>e.Port,StringComparer.Ordinal).Select(group=>group.First()).Take(2).ToArray();
    }

    public bool AcceptManilaDispatch(string vessel)
    {
        if(manilaRun!=null)return false;
        var lead=ManilaLeads().FirstOrDefault(x=>x.Vessel==vessel);
        var ship=world.State.Ships[Player];
        // A close lead can still be attainable by using the actual wind action. Route and supplies remain under the player.
        if(lead==null||lead.Margin< -FullSailAllowance||ship.Cash<ManilaDeposit)return false;
        ship.Cash-=ManilaDeposit;
        manilaRun=new("active",lead);
        RememberDockStep("manila-packet",vessel);
        Note("manila-packet",$"寄出一封河口快信。去{lead.PortName}；不晚於{lead.Name}。押銀 {Money(ManilaDeposit)}。");
        return true;
    }

    private string FollowManilaArrival(string playerPort)
    {
        if(manilaRun is not {Stage:"active",Lead:{} lead})return "";
        var firstRivalBerth=RecentEntries(lead.Departed).LastOrDefault(e=>e.Actor==lead.Vessel&&e.Kind=="arrive"&&e.Port==lead.Port);
        var validDay=world.Day<=lead.Due&&(firstRivalBerth==null||firstRivalBerth.Day>=world.Day);
        if(playerPort==lead.Port&&validDay)
        {
            world.State.Ships[Player].Cash+=ManilaReceipt;
            manilaRun=manilaRun with {Stage="delivered",ResolvedDay=world.Day};
            return $"河口快信先到（同日也算）。收 {Money(ManilaReceipt)} 銀，內含押銀。";
        }
        if(validDay)return "";
        manilaRun=manilaRun with {Stage="missed",ResolvedDay=world.Day};
        return "河口快信已錯過頭封。押銀不退；船貨仍是你的。";
    }
}
