using Voyage.Data;
namespace Voyage.Core;

/// <summary>A small guided scenario driving exactly the same rules as the simulator.</summary>
public sealed class FirstVoyage
{
    readonly World w; readonly MerchantFleet merchants; int step;int qty;long cost,revenue;int embarkDay;
    string destination="manila",last=""; Estimate? estimate;Quote? old,fresh;
    readonly string[] stages=["quotes","cargo","departure","encounter","reroute","arrival","settlement"];
    static string Port(string id)=>id switch {"yuegang"=>"月港","tayouan"=>"大員","manila"=>"馬尼拉",_=>id};
    static string Money(long cents)=>(cents/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
    public FirstVoyage(string worldJson,int seed=1625)
    {
        var catalog=Catalog.Parse(worldJson);w=new(catalog,seed);
        // Three mail boats are on assigned runs; firms and the other coaster keep trading autonomously.
        merchants=new MerchantFleet(catalog.Ports.Select(p=>p.Id),w.Actors.Where(a=>a is not ("coast1" or "coast2" or "coast4")),seed);
        // An actual courier fetched a quote and sailed to the player's port. No remote market lookup.
        Need(w.Apply(new("coast1","sail","yuegang")));
        Need(w.Apply(new("coast2","sail","yuegang")));
        int guard=180;while((w.Observe("coast1").Port!="yuegang"||w.Observe("coast2").Port!="yuegang")&&--guard>0)Tick();
        if(guard==0)throw new InvalidOperationException("起始信船未抵達");
        Tick();old=w.Observe("player").Known["manila"];
    }
    void Tick(){merchants.Act(w);Need(w.Apply(new("player","tick")));}
    static Outcome Need(Outcome o)=>o.Ok?o:throw new InvalidOperationException("指令未成交："+o.Reason);
    public string StageId=>stages[step];
    public bool Finished=>step==6;
    public string Title=>new[]{"月港・信局收到兩份市報","貨棧・配生絲","碼頭・出港試算","海上・對向信船","海圖・決定航向","碼頭・入港成交","首航帳本"}[step];
    public string Summary
    {
        get
        {
            var v=w.Observe("player");
            string price(Quote q)=>$"{Port(q.Port)}：第 {q.Day} 日，每件買入價 {Money(q.Bid["silk"])}；來源 {q.Source}";
            return step switch {
                0=>$"1628 年，信局船長紀行舟在月港等到回航的船。今天第 {w.Day} 日。\n{price(old!)}\n{price(v.Known["tayouan"])}\n這不是即時行情；遠方今天的庫存誰也看不到。",
                1=>$"現金 {Money(v.Cash)}，空艙 {v.Capacity-v.Cargo.Values.Sum()} 件。你打算運多少生絲？",
                2=>$"船上生絲 {qty} 件，成本 {Money(cost)}。目的港：馬尼拉。\n預計售款 {Money(estimate!.ExpectedSale)}，補給 {Money(estimate.SailingCost)}，淨利 {Money(estimate.NetCents)}。報價是第 {estimate.QuoteDay} 日的。",
                3=>$"第 {w.Day} 日，與從馬尼拉來的回程船交會。\n離港時拿的是第 {old!.Day} 日的行情。\n{price(fresh!)}",
                4=>$"保留遠航，還是提早折往大員？\n馬尼拉舊價 {Money(old!.Bid["silk"])} → 新價 {Money(fresh!.Bid["silk"])}。\n{price(v.Known["tayouan"])}\n近港可提早回收資金；近港報價也可能過時。",
                5=>$"航行 {w.Day-embarkDay} 天，已靠泊{Port(destination)}。\n你仍持有 {qty} 件生絲。按結算，以本港實際庫存逐件售出。",
                _=>$"{last}\n預估淨利（原航線）：{Money(estimate!.NetCents)}\n貨款成本：{Money(cost)}\n實收貨款：{Money(revenue)}\n耗用補給：{Money((w.Day-embarkDay)*6L)}\n本航淨利：{Money(revenue-cost-(w.Day-embarkDay)*6L)}"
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
                Need(w.Apply(new("coast4","sail","yuegang")));
                Need(w.Apply(new("player","sail","manila")));
                int guard=180;while(w.Meetings.All(m=>!(m.Day>embarkDay && ((m.First=="player"&&m.Second=="coast4")||(m.First=="coast4"&&m.Second=="player"))))&&--guard>0)Tick();
                if(guard==0||w.Observe("player").Port!="")throw new InvalidOperationException("兩船未在海上相遇");
                fresh=w.Observe("player").Known["manila"];break;
            case 4:
                destination=index==0?"tayouan":"manila";
                if(index==0) Need(w.Apply(new("player","reroute",destination)));
                while(w.Observe("player").Port=="")Tick();
                last=index==0?"採納新情報，改道大員。":"保留原航線，前往馬尼拉。";break;
            case 5:revenue=Need(w.Apply(new("player","sell","silk",qty))).Cents;break;
        }
        step++;
    }
}
