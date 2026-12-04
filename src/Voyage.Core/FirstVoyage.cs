using Voyage.Data;
namespace Voyage.Core;

public enum FirstVoyageScenario { MarketOrders, Ordinary }

public sealed record FirstVoyageRound(FirstVoyageScenario Scenario,int Seed)
{
    public static FirstVoyageRound Opening {get;}=new(FirstVoyageScenario.MarketOrders, FirstVoyage.DefaultSeed);
    public string Key=>Scenario==FirstVoyageScenario.MarketOrders?"orders":"ordinary";
    public FirstVoyageRound Next()=>new(Scenario==FirstVoyageScenario.MarketOrders
        ?FirstVoyageScenario.Ordinary:FirstVoyageScenario.MarketOrders,unchecked(Seed+1));
    public static FirstVoyageRound ParseArguments(IEnumerable<string> args)
    {
        var round=Opening;
        bool sawScenario=false,sawSeed=false;
        foreach(var arg in args)
        {
            if(arg.StartsWith("--demo-scenario=",StringComparison.Ordinal))
            {
                if(sawScenario)throw new ArgumentException("不能重複指定局別。");
                sawScenario=true;
                round=round with{Scenario=ParseScenario(arg["--demo-scenario=".Length..])};
            }
            else if(arg.StartsWith("--demo-seed=",StringComparison.Ordinal))
            {
                if(sawSeed)throw new ArgumentException("不能重複指定種子。");
                sawSeed=true;
                if(!int.TryParse(arg["--demo-seed=".Length..],System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture,out int seed))
                    throw new ArgumentException("種子須為 32 位元整數。");
                round=round with{Seed=seed};
            }
        }
        if(!sawSeed&&round.Scenario==FirstVoyageScenario.Ordinary)
            round=round with{Seed=FirstVoyage.DefaultSeed+1};
        return round;
    }
    public static FirstVoyageScenario ParseScenario(string id)=>id switch {
        "orders"=>FirstVoyageScenario.MarketOrders, "ordinary"=>FirstVoyageScenario.Ordinary,
        _=>throw new ArgumentException("局別須為 orders 或 ordinary。",nameof(id))
    };
}
internal sealed record DemoCharter(string Id,string Home,long CashCents);
public sealed record RouteReport(string PortId,string Name,int QuoteDay,string Source,int BidCents,int DaysLeft,
    long SuppliesLeftCents,long IndicativeNetCents,int? DepartureBidCents);
public sealed record VoyageSettlement(string PortId,string PortName,int Units,int Days,long SalesCents,long PurchaseCents,
    long SupplyCents,long NetCents,long OriginalForecastCents,long ChosenForecastCents);
public sealed record VoyageDashboard(int Year,int Day,long CashCents,int CargoUnits,int FreeCapacity,int Supplies,
    string PortId,string DestinationId);

/// <summary>A small guided scenario driving exactly the same rules as the simulator.</summary>
public sealed class FirstVoyage
{
    readonly World w; readonly MerchantFleet merchants; readonly int startYear;
    readonly DemoCharter[] charters;
    readonly int[] buyingDays;
    readonly int nearMailDeparture, farMailDeparture, nearFirstArrival;
    readonly int publicQuota;
    Quote oldNear=null!, oldFar=null!;
    public FirstVoyageRound Round {get;}
    internal World RulesForTest=>w;
    public const int DefaultSeed = 1625;
    int step,qty,embarkDay;
    long cost,revenue;
    string destination="manila",last=""; Estimate? estimate;Quote? fresh;bool nearMailReceived;
    long chosenForecast;
    static readonly string[] stages=["quotes","cargo","departure","encounter","reroute","arrival","settlement"];
    static string Port(string id)=>id switch {"yuegang"=>"月港","tayouan"=>"大員","manila"=>"馬尼拉",_=>id};
    static string Money(long cents)=>(cents/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
    public FirstVoyage(string worldJson,int seed=DefaultSeed)
        : this(worldJson,new FirstVoyageRound(FirstVoyageScenario.Ordinary,seed)) {}

    public FirstVoyage(string worldJson,FirstVoyageRound round)
    {
        Round=round;
        var catalog=Catalog.Parse(worldJson);
        startYear=catalog.StartYear;
        charters=round.Scenario==FirstVoyageScenario.MarketOrders
            ?Enumerable.Range(1,6).Select(n=>new DemoCharter($"demo_buyer_{n}","tayouan",18_000)).ToArray()
            :[];
        w=new World(catalog,round.Seed,false,charters);
        // Regular merchants keep their existing behavior. Couriers and contractual buyers are on booked runs.
        var scheduled=charters.Select(c=>c.Id).Concat(new[]{"coast1","coast2","coast4"}).ToHashSet();
        merchants=new MerchantFleet(catalog.Ports.Select(p=>p.Id),w.Actors.Where(a=>!scheduled.Contains(a)),round.Seed);
        nearFirstArrival=w.TravelDays("tayouan","yuegang");
        int lastArrival=Math.Max(w.TravelDays("manila","yuegang"),nearFirstArrival);
        farMailDeparture=Math.Max(0,lastArrival-4);
        nearMailDeparture=lastArrival;
        buyingDays=[lastArrival-6,lastArrival-1,lastArrival+5,lastArrival+10];
        publicQuota=Math.Max(1,catalog.Goods.Single(g=>g.Id=="silk").TargetStock*12/100);
        Need(w.Apply(new("coast1","sail","yuegang")));
        Need(w.Apply(new("coast2","sail","yuegang")));
        int guard=180;
        while(w.Observe("coast1").Port!="yuegang"&&--guard>0) Tick();
        if(guard==0)throw new InvalidOperationException("起始信船未抵達");
        Tick();
        var opening=w.Observe("player");
        oldNear=opening.Known["tayouan"];oldFar=opening.Known["manila"];
    }

    void RunCharteredBuying()
    {
        if(charters.Length==0||!buyingDays.Contains(w.Day))return;
        // Contracts may buy no more than the regular level-0 quota. Never manufacture or delete a crate.
        // Leave a visible reserve for everyday buyers. Rejected orders may only be downsized.
        const int portReserve=9;
        foreach(var charter in charters)
        {
            int stock=w.ReadLiveStock(charter.Id,charter.Home,"silk");
            int units=Math.Min(publicQuota,stock-portReserve);
            for(;units>0;units--)
            {
                var receipt=w.Apply(new(charter.Id,"buy","silk",units));
                if(receipt.Ok)break;
                if(receipt.Reason is not ("quota" or "capacity" or "cash" or "stock"))
                    throw new InvalidOperationException("承運船交易異常："+receipt.Reason);
            }
        }
    }
    void Tick()
    {
        if(w.Day==farMailDeparture) Need(w.Apply(new("coast4","sail","yuegang")));
        // The old Tayouan report was already delivered ashore. The courier goes back for another.
        var courier=w.Observe("coast2");
        if(w.Day==nearFirstArrival&&courier.Port=="yuegang")
            Need(w.Apply(new("coast2","sail","tayouan")));
        if(w.Day==nearMailDeparture&&courier.Port=="tayouan")
            Need(w.Apply(new("coast2","sail","yuegang")));
        RunCharteredBuying();
        merchants.Act(w);
        Need(w.Apply(new("player","tick")));
    }
    static Outcome Need(Outcome o)=>o.Ok?o:throw new InvalidOperationException("指令未成交："+o.Reason);
    public string StageId=>stages[step];
    public bool Finished=>step==6;
    public string Title=>new[]{"碼頭傳來兩份市報","配貨：這趟帶多少生絲？","離港前，先算一遍帳","回航的船帶來新消息","要轉向大員，還是繼續南下？","靠岸了，準備賣出生絲","首航結算"}[step];
    public VoyageDashboard Dashboard
    {
        get
        {
            var v=w.Observe("player");int used=v.Cargo.Values.Sum();
            return new(startYear,w.Day,v.Cash,used,v.Capacity-used,v.Supplies,v.Port,v.Destination);
        }
    }
    public Estimate? DepartureEstimate=>estimate;
    public long PurchaseCents=>cost;
    public string ArrivalPortId=>step>=5?destination:"";
    public VoyageSettlement? Settlement
    {
        get
        {
            if(!Finished)return null;
            int days=w.Day-embarkDay;
            long supplies=(long)days*World.SupplyCents;
            return new(destination,Port(destination),qty,days,revenue,cost,supplies,revenue-cost-supplies,
                estimate!.NetCents,chosenForecast);
        }
    }
    // Only what has actually reached the player's ship. Route arithmetic comes from the same world
    // and the same passages as actual movement, never from the illustrative chart.
    public RouteReport[] RouteReports()
    {
        if(step<3||step>4)return [];
        var v=w.Observe("player");
        var reports=new List<RouteReport>();
        foreach(var port in new[]{"tayouan","manila"})
        {
            if(!v.Known.TryGetValue(port,out var received)||!received.Bid.TryGetValue("silk",out int bid))continue;
            int days=w.RedirectDays("player",port);
            long supply=(long)days*World.SupplyCents;
            long tripSupplies=(long)(w.Day-embarkDay)*World.SupplyCents+supply;
            reports.Add(new(port,Port(port),received.Day,received.Source,bid,days,supply,
                (long)bid*qty-cost-tripSupplies,port=="manila"?oldFar.Bid["silk"]:oldNear.Bid["silk"]));
        }
        return reports.ToArray();
    }
    public string Summary
    {
        get
        {
            string stamp(Quote q)=>$"第 {q.Day} 日報價";
            return step switch {
                0=>$"你是月港信局的船長紀行舟。回航船說，馬尼拉一件生絲可賣 {Money(oldFar.Bid["silk"])}（{stamp(oldFar)}）；大員可賣 {Money(oldNear.Bid["silk"])}（{stamp(oldNear)}）。\n遠方行情只能靠船帶回來，今天的成交價還未知。",
                1=>$"三件可以放大好行情，一件占用的現金比較少。此行先按馬尼拉的舊價估算。",
                2=>$"原定去馬尼拉，預估 {estimate!.Days} 天。離港前這筆帳只用手上的舊報價；它不是到港保證。",
                3=>$"{(nearMailReceived?"大員、馬尼拉的兩封新報陸續到手。":"馬尼拉的新報到了。")}返航信船帶來第 {fresh!.Day} 日的馬尼拉報價；原先那張是第 {oldFar.Day} 日。打開報價看看兩條路各變了什麼。",
                4=>$"同一批生絲，目的地只選一個。下方航日由目前船位估算，行情都只代表消息傳出當日。",
                5=>$"出海 {w.Day-embarkDay} 天，已到{Port(destination)}。貨還在船上；靠岸後按本港行情逐件賣出。",
                _=>$"{last} 本航淨利 {Money(Settlement!.NetCents)}；下方用實際單據對帳。"
            };
        }
    }
    public string[] Actions=>step switch {
        0=>["看完報價，去配貨"],1=>["裝 3 件生絲","只裝 1 件生絲"],2=>["出港航向馬尼拉"],3=>["打開新報價"],4=>["改道大員","維持航向馬尼拉"],5=>["賣出生絲並結算"],_=>[]};
    public void Choose(int index)
    {
        if(index<0||index>=Actions.Length)throw new ArgumentOutOfRangeException(nameof(index));
        switch(step){
            case 1:
                qty=index==0?3:1;
                estimate=w.EstimateTrade("player","manila","silk",qty)??throw new InvalidOperationException("缺少目的港市報");
                cost=Need(w.Apply(new("player","buy","silk",qty))).Cents; break;
            case 2:
                embarkDay=w.Day;
                Need(w.Apply(new("player","sail","manila")));
                int guard=180;while(w.Meetings.All(m=>!(m.Day>embarkDay && ((m.First=="player"&&m.Second=="coast4")||(m.First=="coast4"&&m.Second=="player"))))&&--guard>0)Tick();
                if(guard==0||w.Observe("player").Port!="")throw new InvalidOperationException("兩船未在海上相遇");
                var received=w.Observe("player").Known;
                fresh=received["manila"];
                nearMailReceived=received.TryGetValue("tayouan",out var near)&&near.Day>oldNear.Day;
                break;
            case 4:
                destination=index==0?"tayouan":"manila";
                chosenForecast=RouteReports().Single(r=>r.PortId==destination).IndicativeNetCents;
                if(index==0) Need(w.Apply(new("player","reroute",destination)));
                while(w.Observe("player").Port=="")Tick();
                last=index==0?"你在收到新報價後改道，在大員賣出生絲。":"你看過新報價後維持原航線，在馬尼拉賣出生絲。";break;
            case 5:revenue=Need(w.Apply(new("player","sell","silk",qty))).Cents;break;
        }
        step++;
    }
}
