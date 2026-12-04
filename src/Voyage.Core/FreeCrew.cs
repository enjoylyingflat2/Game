namespace Voyage.Core;

public sealed record FreeCrewRoute(string Port,string PortName,string Good,string GoodName,int Units,
    string Source,string Date,int ReportAgeAtArrival,int SailingDays,int NeededSupplies,int ReserveDays,
    long SupplyCents,long EstimateCents,long EstimateAfterSupplyCents);

public sealed partial class FreeVoyage
{
    private int? linJoinedDay;
    public bool LinAboard=>linJoinedDay.HasValue;
    // The early invitation is a personal referral: players can sail on after handing it over.
    // The older six-port courier still unlocks her after the reply, with identical save replay.
    public bool LinHasInvitation=>!LinAboard&&(courierBook.Returned.HasValue||askedCourierDay.HasValue&&courierBook.Delivered.HasValue);
    public bool LinCanBoard=>LinHasInvitation&&world.Observe(Player).Port=="tayouan";

    public bool RecruitLin()
    {
        if(!LinCanBoard)return false;
        linJoinedDay=world.Day;
        RememberDockStep("crew","lin");
        Note("crew","林淺帶著舊秤上了海信號：「別把紙上的銀先當自己的。到了港，再把買賣做實。」");
        return true;
    }

    /// <summary>Compares only what this ship has already heard. It cannot disclose a live foreign bid.</summary>
    public FreeCrewRoute? LinRoute(string good)=>LinRoutes(good).FirstOrDefault();

    public FreeCrewRoute[] LinRoutes(string good)
    {
        if(!LinAboard)return [];
        var ship=world.Observe(Player);
        int units=ship.Cargo.GetValueOrDefault(good);
        if(units<=0)return [];
        const int desiredReserve=5;
        FreeCrewRoute? Read(string port,Quote paper)
        {
            if(port==ship.Port||!paper.Bid.TryGetValue(good,out var bid))return null;
            int days=DaysTo(port);
            if(days<1||days>120||ship.Port.Length==0&&ship.Supplies<days)return null;
            int extra=ship.Port.Length==0?0:Math.Max(0,Math.Min(120,days+desiredReserve)-ship.Supplies);
            long fuel=(long)extra*World.SupplyCents;
            if(fuel>ship.Cash)return null;
            long estimate=(long)bid*units;
            return new(port,PortName(port),good,CargoName(good),units,Name(paper.Source),OfferDate(paper.Day),
                world.Day-paper.Day+days,days,extra,ship.Supplies+extra-days,fuel,estimate,estimate-fuel);
        }
        return RankLinPapers(ship.Known.Where(x=>ports.ContainsKey(x.Key))
            .Select(x=>Read(x.Key,x.Value)).OfType<FreeCrewRoute>());
    }

    internal static FreeCrewRoute[] RankLinPapers(IEnumerable<FreeCrewRoute> known)
    {
        var sorted=known.OrderByDescending(x=>x.EstimateAfterSupplyCents)
            .ThenBy(x=>x.ReportAgeAtArrival).ThenBy(x=>x.SailingDays)
            .ThenBy(x=>x.Port,StringComparer.Ordinal).ToArray();
        if(sorted.Length==0)return [];
        var high=sorted[0];
        // If an almost equally rewarding paper is materially younger, say so first.
        // Do not infer a future market or invent a large price discrepancy from a date.
        var fresher=sorted.Where(r=>r.ReportAgeAtArrival<=high.ReportAgeAtArrival-7&&
            high.EstimateAfterSupplyCents-r.EstimateAfterSupplyCents<=Math.Max(0,high.EstimateAfterSupplyCents)/10)
            .OrderBy(r=>r.ReportAgeAtArrival).ThenByDescending(r=>r.EstimateAfterSupplyCents)
            .ThenBy(r=>r.SailingDays).ThenBy(r=>r.Port,StringComparer.Ordinal).FirstOrDefault();
        return fresher is null?[high]:[fresher,high];
    }
}
