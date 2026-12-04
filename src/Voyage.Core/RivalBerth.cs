namespace Voyage.Core;

public sealed record FreeRivalDeparture(string RivalId,string RivalName,string Good,string GoodName,int Units,
    string Port,string PortName,int DepartureDay,string DepartureDate,int RivalPlannedArrivalDay,string RivalPlannedArrivalDate,
    int PlayerEtaDays,int ArrivalLeadDays,bool HasSupplies,bool SharesCargo,FreeQuote? DeliveredQuote);

public sealed partial class FreeVoyage
{
    private const int BerthNewsDays=9;
    private sealed record QuayReceipt(string Actor,string Port,string Good,int Units,int DepartureDay,int Passage);
    private readonly List<QuayReceipt> dockPapers=new();

    // 沈照汐 only passes on receipts and departure calls the player could personally witness at
    // Yuegang. This never looks up a rival's true hold, subsequent diversion or a remote live market.
    private void WatchYuegangDepartures(int firstReceipt)
    {
        dockPapers.RemoveAll(p=>p.DepartureDay+BerthNewsDays<world.Day);
        var receipts=world.Ledger.Skip(firstReceipt).Where(e=>e.Port=="yuegang").ToArray();
        foreach(var start in receipts.Where(e=>e.Kind=="sail"&&catalog.Companies.Any(c=>c.Id==e.Actor)))
        {
            var charter=receipts.TakeWhile(e=>!ReferenceEquals(e,start))
                .Where(e=>e.Actor==start.Actor&&e.Kind is "buy" or "sell")
                .GroupBy(e=>e.Target,StringComparer.Ordinal);
            foreach(var lot in charter)
            {
                int loaded=lot.Sum(e=>e.Kind=="buy"?e.Units:-e.Units);
                if(loaded>0)dockPapers.Add(new(start.Actor,start.Target,lot.Key,loaded,start.Day,start.Units));
            }
        }
    }

    public FreeRivalDeparture[] YuegangDepartures(string good="")
    {
        var self=world.Observe(Player);
        if(self.Port!="yuegang")return [];
        return dockPapers.Where(p=>world.Day-p.DepartureDay<=BerthNewsDays&&(good==""||good==p.Good))
            .OrderByDescending(p=>self.Cargo.GetValueOrDefault(p.Good)>0).ThenByDescending(p=>p.DepartureDay)
            .ThenBy(p=>p.Actor,StringComparer.Ordinal).ThenBy(p=>p.Good,StringComparer.Ordinal)
            .Select(p=>{
                var rivalArrival=p.DepartureDay+p.Passage;
                int eta=world.TravelDays("yuegang",p.Port);
                var lastKnown=self.Known.GetValueOrDefault(p.Port);
                var bid=lastKnown==null?null:new FreeQuote(p.Port,PortName(p.Port),p.Good,CargoName(p.Good),
                    lastKnown.Day,Name(lastKnown.Source),lastKnown.Bid[p.Good]);
                return new FreeRivalDeparture(p.Actor,Name(p.Actor),p.Good,CargoName(p.Good),p.Units,p.Port,PortName(p.Port),
                    p.DepartureDay,OfferDate(p.DepartureDay),rivalArrival,OfferDate(rivalArrival),eta,
                    rivalArrival-(world.Day+eta),eta<=self.Supplies,self.Cargo.GetValueOrDefault(p.Good)>0,bid);
            }).ToArray();
    }
}
