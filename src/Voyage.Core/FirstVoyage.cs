using Voyage.Data;
namespace Voyage.Core;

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
    public const int DefaultSeed = 1625;
    int step,qty,embarkDay;
    long cost,revenue;
    string destination="manila",last=""; Estimate? estimate;Quote? old,fresh;
    long chosenForecast;
    static readonly string[] stages=["quotes","cargo","departure","encounter","reroute","arrival","settlement"];
    static string Port(string id)=>id switch {"yuegang"=>"月港","tayouan"=>"大員","manila"=>"馬尼拉",_=>id};
    static string Money(long cents)=>(cents/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
    public FirstVoyage(string worldJson,int seed=DefaultSeed)
    {
        var catalog=Catalog.Parse(worldJson);startYear=catalog.StartYear;w=new(catalog,seed);
        // Three mail boats are on assigned runs; firms and the other coaster keep trading autonomously.
        merchants=new MerchantFleet(catalog.Ports.Select(p=>p.Id),w.Actors.Where(a=>a is not ("coast1" or "coast2" or "coast4")),seed);
        // An actual courier fetched a quote and sailed to the player's port. No remote market lookup.
        int lastArrival=Math.Max(w.TravelDays("manila","yuegang"),w.TravelDays("tayouan","yuegang"));
        int secondCourierLeaves=Math.Max(0,lastArrival-4);
        Need(w.Apply(new("coast1","sail","yuegang")));
        Need(w.Apply(new("coast2","sail","yuegang")));
        // The next report is already on the water when we sail. The ships cross early enough
        // that changing course can genuinely save time; the scenario never discounts sailing days.
        int guard=180;
        while((w.Observe("coast1").Port!="yuegang"||w.Observe("coast2").Port!="yuegang")&&--guard>0)
        {
            if(w.Day==secondCourierLeaves)Need(w.Apply(new("coast4","sail","yuegang")));
            Tick();
        }
        if(guard==0)throw new InvalidOperationException("起始信船未抵達");
        Tick();old=w.Observe("player").Known["manila"];
    }
    void Tick(){merchants.Act(w);Need(w.Apply(new("player","tick")));}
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
                (long)bid*qty-cost-tripSupplies,port=="manila"?old!.Bid["silk"]:null));
        }
        return reports.ToArray();
    }
    public string Summary
    {
        get
        {
            var v=w.Observe("player");
            string stamp(Quote q)=>$"第 {q.Day} 日報價";
            return step switch {
                0=>$"你是月港信局的船長紀行舟。回航船說，馬尼拉一件生絲可賣 {Money(old!.Bid["silk"])}（{stamp(old)}）；大員可賣 {Money(v.Known["tayouan"].Bid["silk"])}（{stamp(v.Known["tayouan"])}）。\n遠方行情只能靠船帶回來，今天的成交價還未知。",
                1=>$"三件可以放大好行情，一件占用的現金比較少。此行先按馬尼拉的舊價估算。",
                2=>$"原定去馬尼拉，預估 {estimate!.Days} 天。離港前這筆帳只用手上的舊報價；它不是到港保證。",
                3=>$"海上遇見馬尼拉返航的信船。它帶回第 {fresh!.Day} 日的報價；原先那張是第 {old!.Day} 日。打開報價比較兩條路。",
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
                fresh=w.Observe("player").Known["manila"];break;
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
