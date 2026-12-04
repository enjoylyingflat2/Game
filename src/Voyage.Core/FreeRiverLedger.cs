namespace Voyage.Core;

public sealed record FreeRiverRoute(string Id,string Good,string GoodName,string Port,string PortName,int Days,
    long? AskCents,int? BidCents,string? PaperDate,string? PaperSource,int? AgeAtArrival,int ExtraFood,long FoodCents);

public sealed record FreeRiverLedger(string Phase,string Good,string GoodName,string Port,string PortName,
    int Loaded,int Sold,long PaidCents,long ReceivedCents,FreeRiverRoute[] Routes);

public sealed partial class FreeVoyage
{
    public const int RiverLot=3;
    private const string RiverPort="hoian";
    static readonly (string Id,string Good,string Port)[] RiverRoutes=[("near","sugar","macau"),("far","agarwood","manila")];
    private sealed record RiverTrip(string Route,int Loaded,int Sold,long PaidCents,long ReceivedCents,bool Finished);
    private RiverTrip? riverTrip;
    private bool RiverEnabled=>ports.ContainsKey(RiverPort)&&RiverRoutes.All(r=>
        ports.ContainsKey(r.Port)&&catalog.Goods.Any(g=>g.Id==r.Good));

    public FreeRiverLedger? RiverLedger
    {
        get
        {
            if(!RiverEnabled)return null;
            var ship=world.Observe(Player);
            if(riverTrip is {} trip)
            {
                var route=RiverRoutes.Single(x=>x.Id==trip.Route);
                return new(trip.Finished?"finished":"active",route.Good,CargoName(route.Good),
                    route.Port,PortName(route.Port),trip.Loaded,trip.Sold,trip.PaidCents,trip.ReceivedCents,[]);
            }
            if(ship.Port==RiverPort)
                return new("pitch","","","","",0,0,0,0,RiverRoutes.Select(route=>
                {
                    int days=DaysTo(route.Port),extra=Math.Max(0,days+5-ship.Supplies);
                    var quote=CompareReports(route.Good,route.Port).FirstOrDefault(r=>r.Port==route.Port);
                    return new FreeRiverRoute(route.Id,route.Good,CargoName(route.Good),route.Port,PortName(route.Port),
                        days,TradePreview(route.Good,RiverLot).BuyCents,quote?.BidCents,quote?.Date,quote?.Source,
                        quote?.AgeAtArrival,extra,extra*World.SupplyCents);
                }).ToArray());
            return NorthChartProgress is "kept" or "returned"||visits.Select(v=>v.Port).Distinct().Count()>=4
                ?new("hint","","",RiverPort,PortName(RiverPort),0,0,0,0,[]):null;
        }
    }

    public bool RiverLedgerAction(string action)
    {
        var ship=world.Observe(Player);
        if(!RiverEnabled||ship.Port.Length==0)return false;
        if(action=="drop")
        {
            if(riverTrip is not {Finished:false})return false;
            riverTrip=null;
            Note("river-ledger","收起河埠茶肆的約定。船上的貨仍是你的，想怎麼賣都行。");
        }
        else
        {
            var route=RiverRoutes.FirstOrDefault(x=>x.Id==action);
            if(route.Id==null||ship.Port!=RiverPort||riverTrip!=null)return false;
            riverTrip=new(route.Id,0,0,0,0,false);
            Note("river-ledger",$"阮氏蓮要一張真帳：從會安裝 {RiverLot} 件{CargoName(route.Good)}，到{PortName(route.Port)}實賣。沒有交期。");
        }
        RememberDockStep("river-ledger",action);
        return true;
    }

    private void FollowRiverTrade(string good, bool buy, Outcome trade, bool bulkPaper=false)
    {
        if(!trade.Ok||riverTrip is not {Finished:false} trip)return;
        var route=RiverRoutes.Single(x=>x.Id==trip.Route);
        if(good!=route.Good)return;
        var ship=world.Observe(Player);
        if(buy)
        {
            if(ship.Port!=RiverPort||trip.Loaded+trip.Sold>=RiverLot)return;
            int add=Math.Min(RiverLot-trip.Loaded-trip.Sold,trade.Units);
            long cost=(trade.Cents*add+trade.Units-1)/trade.Units;
            riverTrip=trip with {Loaded=trip.Loaded+add,PaidCents=trip.PaidCents+cost};
            return;
        }
        if(bulkPaper||ship.Port!=route.Port)
        {
            var left=Math.Min(trip.Loaded,ship.Cargo.GetValueOrDefault(good));
            riverTrip=trip with {Loaded=left};
            return;
        }
        int moved=Math.Min(trip.Loaded,trade.Units);
        int sold=trip.Sold+moved;
        riverTrip=trip with {Loaded=trip.Loaded-moved,Sold=sold,
            ReceivedCents=trip.ReceivedCents+trade.Cents*moved/trade.Units,Finished=sold==RiverLot};
        if(riverTrip.Finished)
            Note("river-ledger",$"{PortName(route.Port)}的市秤把真帳寫完了。阮氏蓮記下這一程，沒有另發賞銀。");
    }

    private void PreserveRiverLot()
    {
        if(riverTrip is not {Finished:false} trip)return;
        string good=RiverRoutes.Single(x=>x.Id==trip.Route).Good;
        riverTrip=trip with {Loaded=Math.Min(trip.Loaded,world.Observe(Player).Cargo.GetValueOrDefault(good))};
    }
}
