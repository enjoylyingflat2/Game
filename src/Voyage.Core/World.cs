using System.Collections.ObjectModel;
using System.Text;
using Voyage.Data;
namespace Voyage.Core;

/// <summary>One rule entry point. The same actor capabilities and transaction boundary apply to UI, AI and replay.</summary>
public sealed partial class World
{
    public const int SupplyCents=6;
    readonly Catalog catalog;
    readonly Dictionary<string,Port> ports;
    readonly Dictionary<string,Good> goods;
    internal WorldState State {get;private set;}
    public int Day=>State.Day;
    public IReadOnlyList<string> Actors {get;}
    public IReadOnlyList<Entry> Ledger=>State.Ledger;
    public IReadOnlyList<Meeting> Meetings=>State.Meetings;
    public IReadOnlyList<ReplayFrame> Replay=>frames;
    readonly List<ReplayFrame> frames=new();
    readonly bool recording,coastalOffers;
    public World(Catalog catalog,int seed,bool recordReplay=false)
        : this(catalog,seed,recordReplay,[]) {}

    // Demo charters are separate accounts, not free modifiers to stock or prices.
    // The persistent/simulation world keeps its ordinary roster by default.
    internal World(Catalog catalog,int seed,bool recordReplay,IReadOnlyList<DemoCharter> charters,bool coastalOffers=false)
    {
        this.catalog=catalog; ports=catalog.Ports.ToDictionary(p=>p.Id); goods=catalog.Goods.ToDictionary(g=>g.Id);
        recording=recordReplay; this.coastalOffers=coastalOffers; State=new WorldState{Seed=seed};
        foreach(var port in catalog.Ports)
        {
            var m=new MarketState(); State.Markets.Add(port.Id,m);
            foreach(var g in catalog.Goods)
            {
                m.Stock[g.Id]=Math.Max(1,g.TargetStock*(85+Next("market",31))/100); m.Recovery[g.Id]=0;
            }
        }
        void Ship(string name,string port,int hull,long cash)=>State.Ships.Add(name,new ShipState{Port=port,Capacity=catalog.Hulls[hull].Capacity,Cash=cash});
        Ship("player","yuegang",1,20000);
        foreach(var company in catalog.Companies) Ship(company.Id,company.Home,1,20000);
        Ship("coast1","manila",0,11000); Ship("coast2","tayouan",0,11000);
        Ship("coast3",catalog.Ports[^1].Id,0,11000); Ship("coast4",coastalOffers?"macau":"manila",0,11000);
        foreach(var charter in charters) Ship(charter.Id,charter.Home,1,charter.CashCents);
        Actors=Array.AsReadOnly(State.Ships.Keys.ToArray());
        foreach(var port in catalog.Ports) TakeSnapshot(port.Id);
        foreach(var (id,ship) in State.Ships) DockExchange(id,ship);
    }
    internal int Next(string stream,int max)
    {
        if(max<1) throw new ArgumentOutOfRangeException(nameof(max));
        if(!State.Streams.TryGetValue(stream,out uint x))
        {
            x=2166136261u ^ (uint)State.Seed;
            foreach(byte b in Encoding.UTF8.GetBytes(stream)) x=unchecked((x^b)*16777619u);
            if(x==0) x=0x9e3779b9;
        }
        x^=x<<13; x^=x>>17; x^=x<<5; State.Streams[stream]=x;
        return (int)((ulong)x*(uint)max>>32);
    }
    static IReadOnlyDictionary<string,T> Copy<T>(Dictionary<string,T> map)=>new ReadOnlyDictionary<string,T>(new Dictionary<string,T>(map));
    public View Observe(string actor)
    {
        var s=State.Ships[actor];return new(actor,s.Port,s.Destination,s.Remaining,s.Cash,s.Capacity,Copy(s.Cargo),Copy(s.Known),s.Supplies);
    }
    public int TravelDays(string from,string to)=>catalog.TravelDays(from,to,Month);
    int Month=>((Day%365)*12/365)+1;
    public int ReadLiveStock(string actor,string port,string good)
    {
        if(!State.Ships.TryGetValue(actor,out var s)||s.Port!=port||port=="") throw new UnauthorizedAccessException("未靠港，不能看即時庫存");
        return State.Markets[port].Stock[good];
    }
    public int MarketVersion(string actor)
    {
        var s=State.Ships[actor]; if(s.Port=="") throw new InvalidOperationException("尚未靠港");
        return State.Markets[s.Port].Version;
    }
    public Outcome Apply(Order command)
    {
        var before=Day;var result=Execute(command);
        if(recording) frames.Add(new(before,command,Hash()));
        return result;
    }
    public IReadOnlyList<Outcome> ApplyBatch(IReadOnlyList<Order> orders)
    {
        if(orders.Any(x=>x.Kind is not ("buy" or "sell"))) throw new ArgumentException("批次僅接受交易");
        var rank=Actors.Select((actor,index)=>(actor,index)).ToDictionary(x=>x.actor,x=>x.index);
        var output=new Outcome[orders.Count];
        foreach(var i in Enumerable.Range(0,orders.Count).OrderBy(i=>State.Ships.TryGetValue(orders[i].Actor,out var s)?s.Port:"",StringComparer.Ordinal)
            .ThenBy(i=>rank.TryGetValue(orders[i].Actor,out var r)?(r-Day%Actors.Count+Actors.Count)%Actors.Count:int.MaxValue))
            output[i]=Apply(orders[i]);
        return output;
    }
    Outcome Execute(Order c)
    {
        if(!State.Ships.TryGetValue(c.Actor,out var s)) return Outcome.No("actor");
        if(c.Quantity<1) return Outcome.No("quantity");
        if(c.Kind is "tick" or "wait"){if(c.Quantity!=1)return Outcome.No("one-day"); Advance(); return Outcome.Yes(1);}
        if(c.Kind=="survey-watch")
        {
            if(c.Quantity!=1||s.Port!=""||s.Supplies<=s.Remaining)return Outcome.No("survey-watch");
            Log(c.Actor,"survey-watch",s.Origin,s.Destination,1,0);
            Advance(c.Actor);
            return Outcome.Yes(1);
        }
        if(c.Kind=="press-sail")
        {
            // Only the free captain may request this. The entire action must fit in one passage.
            if(c.Actor!="player"||c.Quantity!=1||s.Port!=""||s.Remaining<=2||
                s.Path[0].Days-s.LegDay<2||s.Supplies<=s.Remaining)return Outcome.No("press-sail");
            Advance(pressing:c.Actor);
            return Outcome.Yes(2);
        }
        if(c.Kind=="reroute") return Depart(c.Actor,s,c.Target,true);
        if(c.Kind=="discard-wet")
        {
            if(s.Port!="")return Outcome.No("not-at-sea");
            if(c.Quantity!=1||!goods.ContainsKey(c.Target))return Outcome.No("wet-cargo");
            int held=s.Cargo.GetValueOrDefault(c.Target);
            if(held<1)return Outcome.No("cargo");
            if(held==1)s.Cargo.Remove(c.Target);else s.Cargo[c.Target]=held-1;
            Log(c.Actor,"wet",s.Origin,c.Target,1,0);
            return Outcome.Yes(1);
        }
        if(s.Port=="") return Outcome.No("at-sea");
        var m=State.Markets[s.Port];
        if(c.Version>=0&&c.Version!=m.Version) return Outcome.No("version");
        switch(c.Kind)
        {
            case "buy":case "sell": return Trade(c,s,m);
            case "buyer-offer": return PostBuyerOffer(c,s);
            case "buyer-deliver": return AcceptBuyerOffer(c,s);
            case "sail":return Depart(c.Actor,s,c.Target,false);
            case "refill":
                if(c.Quantity>120-s.Supplies) return Outcome.No("supplies-limit");
                long fee=(long)c.Quantity*SupplyCents;
                if(s.Cash<fee)return Outcome.No("cash");
                s.Supplies+=c.Quantity;s.Cash-=fee;Log(c.Actor,"refill",s.Port,"",c.Quantity,fee);return Outcome.Yes(c.Quantity,fee);
            case "build":
                int level=s.Halls.GetValueOrDefault(s.Port);
                if(level>=3)return Outcome.No("level");
                long cost=HallBuildCost(level);
                if(s.Cash<cost)return Outcome.No("cash");
                s.Halls[s.Port]=level+1;s.Cash-=cost;Log(c.Actor,"build",s.Port,"",1,cost);return Outcome.Yes(1,cost);
            default:return Outcome.No("kind");
        }
    }
    void Log(string actor,string kind,string port,string target,int n,long cents)
    {
        State.Ledger.Add(new(Day,actor,kind,port,target,n,cents));
        RecordPilotEntry(actor,kind,port);
    }
    static string QuotaWindow(ShipState s,Good good)=>s.Port+"/"+good.Id;
    static int RemainingQuota(ShipState s,Good good)=>WindowQuota(good.TargetStock,s.Halls.GetValueOrDefault(s.Port))-
        s.Purchased.GetValueOrDefault(QuotaWindow(s,good));

    Outcome PriceTrade(string actor,ShipState s,MarketState m,Good good,int n,bool buy)
    {
        if(n<1)return Outcome.No("quantity");
        int stock=m.Stock[good.Id],carried=s.Cargo.GetValueOrDefault(good.Id);
        if(buy)
        {
            if(n>stock)return Outcome.No("stock");
            if(n>s.Capacity-s.Cargo.Values.Sum()-OfferReservedSpace(actor))return Outcome.No("capacity");
            if(n>RemainingQuota(s,good))return Outcome.No("quota");
        }
        else if(n>carried)return Outcome.No("cargo");
        int mult=ports[s.Port].Market[good.Id];long total=0;
        for(int i=0;i<n;i++)total+=MarketRules.Unit(good.BaseCents,mult,good.TargetStock,buy?stock-1-i:stock+i,buy);
        if(buy&&total>s.Cash)return Outcome.No("cash");
        return Outcome.Yes(n,total);
    }

    internal (int MaxBuy,int MaxSell,Outcome Buy,Outcome Sell) TradePreview(string actor,string code,int units)
    {
        if(!State.Ships.TryGetValue(actor,out var s)||s.Port=="")
            return (0,0,Outcome.No("at-sea"),Outcome.No("at-sea"));
        if(!goods.TryGetValue(code,out var g))
            return (0,0,Outcome.No("good"),Outcome.No("good"));
        var m=State.Markets[s.Port];int stock=m.Stock[code];
        int ceiling=Math.Min(stock,Math.Min(s.Capacity-s.Cargo.Values.Sum()-OfferReservedSpace(actor),RemainingQuota(s,g)));
        int maxBuy=0,mult=ports[s.Port].Market[code];long total=0;
        while(maxBuy<ceiling)
        {
            total+=MarketRules.Unit(g.BaseCents,mult,g.TargetStock,stock-1-maxBuy,true);
            if(total>s.Cash)break;
            maxBuy++;
        }
        // All validation and exact cent rounding used at submit time also apply to the selected preview.
        return (maxBuy,s.Cargo.GetValueOrDefault(code),PriceTrade(actor,s,m,g,units,true),PriceTrade(actor,s,m,g,units,false));
    }

    Outcome Trade(Order c, ShipState s, MarketState m)
    {
        if(!goods.TryGetValue(c.Target,out var good))return Outcome.No("good");
        int n=c.Quantity;
        bool buy=c.Kind=="buy";
        var receipt=PriceTrade(c.Actor,s,m,good,n,buy);
        if(!receipt.Ok)return receipt;
        m.Stock[good.Id]+=buy?-n:n;
        s.Cash+=buy?-receipt.Cents:receipt.Cents;
        int left=s.Cargo.GetValueOrDefault(good.Id)+(buy?n:-n);
        if(left==0)s.Cargo.Remove(good.Id);else s.Cargo[good.Id]=left;
        if(buy)
        {
            string window=QuotaWindow(s,good);
            s.Purchased[window]=s.Purchased.GetValueOrDefault(window)+n;
        }
        m.Version++;Log(c.Actor,c.Kind,s.Port,good.Id,n,receipt.Cents);
        return receipt;
    }
    public Estimate? EstimateTrade(string actor,string destination,string good,int quantity)
    {
        if(!State.Ships.TryGetValue(actor,out var s)||s.Port==""||!goods.TryGetValue(good,out var g)||quantity<1||
           !s.Known.TryGetValue(destination,out var q)||!q.Bid.TryGetValue(good,out var bid))return null;
        var market=State.Markets[s.Port]; int stock=market.Stock[good];
        int limit=WindowQuota(g.TargetStock,s.Halls.GetValueOrDefault(s.Port));
        if(quantity>stock||quantity>s.Capacity-s.Cargo.Values.Sum()-OfferReservedSpace(actor)||quantity>limit-s.Purchased.GetValueOrDefault(s.Port+"/"+good))return null;
        int days=TravelDays(s.Port,destination);long buy=0;
        for(int i=0;i<quantity;i++)buy+=MarketRules.Unit(g.BaseCents,ports[s.Port].Market[good],g.TargetStock,stock-i-1,true);
        if(buy>s.Cash||days>s.Supplies)return null;
        long sale=(long)quantity*bid,fee=(long)days*SupplyCents;return new(days,q.Day,q.Source,buy,sale,fee,sale-buy-fee);
    }
}
