using Voyage.Data;

namespace Voyage.Core;

public readonly record struct FreePoint(double Lat,double Lon);
public sealed record FreePort(string Id,string Name,double Lat,double Lon,string Specialty);
public sealed record FreeLane(string From,string To,FreePoint[] Points);
public sealed record FreeShip(string Id,string Name,string Port,string Destination,double Lat,double Lon,double HeadingDegrees,bool Player);
public sealed record FreeStatus(int Day,string Date,string Season,string Wind,string Port,string Destination,int Remaining,long Cash,int Cargo,int Capacity,int Supplies);
public sealed record FreeMarketRow(string Id,string Name,int Stock,int Held,int AskCents,int BidCents);
public sealed record FreeQuote(string Port,string PortName,string Good,string GoodName,int Day,string Source,int BidCents);
public sealed record FreeCargoChoice(string Id,string Name,int Held);
public sealed record FreeTradePreview(int Quantity,int MaxBuy,int MaxSell,long? BuyCents,long? SellCents,string BuyBlock,string SellBlock);
public sealed record FreeIntelRow(string Port,string PortName,bool Focused,int DaysToPort,int? BidCents,
    string? Date,int? AgeNow,int? AgeAtArrival,string? Source);
public sealed record FreeEvent(string Kind,string Message,int Day);
public sealed record FreeVisit(string Port,string Name,int Day);
public sealed record FreeEncounterChange(string CarrierId,string CarrierName,string Port,string PortName,
    string Good,string GoodName,int Held,int BidCents,int? OldBidCents,string Date,int AgeNow,int AgeAtArrival,int EtaDays,
    long? NominalLotDeltaCents,bool OnCourse,bool NeedsDecision,string? OldDate,int? OldAgeAtArrival);
public sealed record FreeEncounterHint(string PartnerId,string PartnerName,FreeEncounterChange[] Changes,
    FreeBuyerOffer[] NewOffers,bool NeedsDecision,string DecisionBuyerId);
public sealed record FreeTavernClue(string Keeper,string Good,string GoodName,int Held,bool UsedHold,FreeIntelRow? Lead);
public sealed record FreeBuyerOffer(string Good,string GoodName,int Units,long TotalCents,string BuyerName,
    string PostedDate,string DueDate,int DaysLeft,string Port,string PortName,int EtaDays,int Held,
    string State,bool CanDeliver,long? LocalMarketCents,string BuyerId,string Dispatch);

/// <summary>The player and the autonomous ships use the same economy, route network and day clock.</summary>
public sealed partial class FreeVoyage
{
    public const int DefaultSeed=1628;
    const string Player="player";
    private const int FirstFreeSailingDay=8;
    private readonly World world;
    private readonly Catalog catalog;
    private readonly MerchantFleet fleet;
    private readonly Dictionary<string,CoastalOfferPilot> buyers=new(StringComparer.Ordinal);
    private readonly Dictionary<string,BuyerOffer> papers=new(StringComparer.Ordinal);
    private string selectedBuyer="";
    private BuyerOffer? knownOffer=>papers.GetValueOrDefault(selectedBuyer);
    private readonly HashSet<string> notedExpiry=new(StringComparer.Ordinal);
    private readonly Dictionary<string,FreePort> ports;
    private readonly Dictionary<string,string> shipNames;
    private readonly Dictionary<(string,string),RouteGeometry> geometry=new();
    private readonly List<FreeVisit> visits=new();

    public FreeVoyage(string json,int seed=DefaultSeed,string? origin=null)
    {
        Origin=FindOrigin(origin);
        catalog=Catalog.Parse(json);
        dockCatalogText=json;
        dockCatalogHash=DockHash(json);
        if(CoastalOfferPilot.Fits(catalog))
            foreach(var id in new[]{CoastalOfferPilot.First,CoastalOfferPilot.Second})buyers.Add(id,new(catalog,id));
        world=new World(catalog,seed,false,[],buyers.Count>0);
        ApplyStartingOrigin();
        fleet=new MerchantFleet(catalog.Ports.Select(p=>p.Id),
            world.Actors.Where(a=>!buyers.ContainsKey(a)),seed);
        Ports=Array.AsReadOnly(catalog.Ports.Select(p=>new FreePort(p.Id,p.Name,p.Lat,p.Lon,
            string.Join("、",p.Market.OrderBy(x=>x.Value).Take(2).Select(x=>catalog.Goods.Single(g=>g.Id==x.Key).Name)))).ToArray());
        ports=Ports.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        Lanes=Array.AsReadOnly(catalog.Lanes.Select(l=>new FreeLane(l.From,l.To,
            new[]{Point(l.From)}.Concat(l.Via.Select(p=>new FreePoint(p.Lat,p.Lon))).Append(Point(l.To)).ToArray())).ToArray());
        foreach(var lane in Lanes)
        {
            bool forward=string.CompareOrdinal(lane.From,lane.To)<0;
            if(forward)geometry.Add((lane.From,lane.To),new RouteGeometry(lane.Points));
            else geometry.Add((lane.To,lane.From),new RouteGeometry(lane.Points.Reverse().ToArray()));
        }
        shipNames=catalog.Companies.ToDictionary(c=>c.Id,c=>c.Name,StringComparer.Ordinal);
        shipNames.Add(Player,"紀行舟・海信號");
        shipNames.Add("coast1","跑潮號");shipNames.Add("coast2","渡月號");
        shipNames.Add("coast3","篷光號");shipNames.Add("coast4","返雲號");

        // These are real, paid trading days, not invented remote prices. Start at a busy harbor.
        foreach(var b in buyers.Values)b.Prepare(world);
        for(int i=0;i<FirstFreeSailingDay;i++) AdvanceWorld();
        foreach(var b in buyers.Values)b.DayAtPort(world,null);
        var found=DiscoverAtPort();
        visits.Add(new("yuegang",PortName("yuegang"),world.Day));
        LastEvent=new("welcome",found.Length>0?"月港碼頭有船單。先看哪艘順路，也可以自己跑商。":"從月港啟航。先看貨價與補給，選一個你想去的港。",world.Day);
    }

    public IReadOnlyList<FreePort> Ports { get; }
    public IReadOnlyList<FreeLane> Lanes { get; }
    public IReadOnlyList<FreeVisit> Visits=>visits.AsReadOnly();
    public FreeEvent? LastEvent { get; private set; }
    public FreeEncounterHint? LastEncounter { get; private set; }
    public string? LastOfferResult { get; private set; }
    public bool AtSea=>world.State.Ships[Player].Port.Length==0;
    internal World RulesForTest=>world;
    public string PortName(string id)=>ports.TryGetValue(id,out var port)?port.Name:id;
    private FreePoint Point(string id)=>new(ports[id].Lat,ports[id].Lon);
    private string Name(string id)=>shipNames.TryGetValue(id,out var name)?name:PortName(id);
    private string CargoName(string id)=>catalog.Goods.FirstOrDefault(g=>g.Id==id)?.Name??id;

    public FreeStatus Status
    {
        get
        {
            var p=world.Observe(Player);
            int phase=(world.Day%365)*12/365+1;
            string season=phase is 11 or 12 or 1 or 2 or 3?"東北季風":phase is >=5 and <=9?"西南季風":"換季";
            string wind=season=="東北季風"?"東北來風，南下較順":season=="西南季風"?"西南來風，北上較順":"季風交替，航程依航道";
            var day=CalendarDate(world.Day);
            return new(world.Day,$"{day.Year} 年 {day.Month:00} 月 {day.Day:00} 日",season,wind,
                p.Port,p.Destination,p.Remaining,p.Cash,p.Cargo.Values.Sum(),p.Capacity,p.Supplies);
        }
    }

    public FreeMarketRow[] Market()
    {
        var player=world.Observe(Player);
        if(player.Port=="")return [];
        var local=catalog.Ports.Single(p=>p.Id==player.Port);
        return catalog.Goods.Select(g=>{
            int stock=world.ReadLiveStock(Player,player.Port,g.Id),factor=local.Market[g.Id];
            return new FreeMarketRow(g.Id,g.Name,stock,player.Cargo.GetValueOrDefault(g.Id),
                MarketRules.Unit(g.BaseCents,factor,g.TargetStock,Math.Max(0,stock-1),true),
                MarketRules.Unit(g.BaseCents,factor,g.TargetStock,stock,false));
        }).ToArray();
    }

    public FreeQuote[] Reports()
    {
        var player=world.Observe(Player);
        return player.Known.Values.Where(q=>q.Port!=player.Port).OrderBy(q=>q.Port,StringComparer.Ordinal)
            .SelectMany(q=>catalog.Goods.Select(g=>new FreeQuote(q.Port,PortName(q.Port),g.Id,g.Name,q.Day,Name(q.Source),q.Bid[g.Id])))
            .ToArray();
    }

    public FreeCargoChoice[] Manifest()
    {
        var p=world.Observe(Player);
        return catalog.Goods.Select(g=>new FreeCargoChoice(g.Id,g.Name,p.Cargo.GetValueOrDefault(g.Id)))
            .OrderByDescending(x=>x.Held>0).ToArray();
    }

    public FreeTradePreview TradePreview(string good,int quantity)
    {
        var p=world.TradePreview(Player,good,quantity);
        return new(quantity,p.MaxBuy,p.MaxSell,p.Buy.Ok?p.Buy.Cents:null,p.Sell.Ok?p.Sell.Cents:null,
            p.Buy.Ok?"":Explain(p.Buy.Reason),p.Sell.Ok?"":Explain(p.Sell.Reason));
    }

    public FreeIntelRow[] CompareReports(string good,string focalPort="")
    {
        if(!catalog.Goods.Any(g=>g.Id==good))throw new ArgumentException("沒有這種貨物",nameof(good));
        var player=world.Observe(Player);
        if(player.Destination.Length!=0)focalPort=player.Destination;
        if(focalPort==player.Port||!ports.ContainsKey(focalPort))focalPort="";
        FreeIntelRow Row(string id,bool focus)
        {
            int eta=player.Port!=""?world.TravelDays(player.Port,id):world.RedirectDays(Player,id);
            if(!player.Known.TryGetValue(id,out var q))
                return new(id,PortName(id),focus,eta,null,null,null,null,null);
            int age=world.Day-q.Day;
            string stamp=CalendarDate(q.Day).ToString("yyyy/MM/dd",System.Globalization.CultureInfo.InvariantCulture);
            return new(id,PortName(id),focus,eta,q.Bid[good],stamp,age,age+eta,Name(q.Source));
        }

        var choices=player.Known.Keys.Where(p=>p!=player.Port&&p!=focalPort).Select(p=>Row(p,false)).ToArray();
        var rows=new List<FreeIntelRow>();
        if(focalPort.Length>0)rows.Add(Row(focalPort,true));
        // Keep a fresher option based on report age on arrival (not just distance), then
        // one distinct higher quoted selling price. A price is never predicted for an unknown port.
        var freshest=choices.OrderBy(p=>p.AgeAtArrival).ThenBy(p=>p.DaysToPort)
            .ThenByDescending(p=>p.BidCents).ThenBy(p=>p.Port,StringComparer.Ordinal).FirstOrDefault();
        if(freshest!=null)rows.Add(freshest);
        var high=choices.Where(p=>p.Port!=freshest?.Port).OrderByDescending(p=>p.BidCents)
            .ThenBy(p=>p.AgeAtArrival).ThenBy(p=>p.Port,StringComparer.Ordinal).FirstOrDefault();
        if(high!=null)rows.Add(high);
        var extra=choices.Where(p=>rows.All(r=>r.Port!=p.Port)).OrderBy(p=>p.AgeAtArrival)
            .ThenBy(p=>p.Port,StringComparer.Ordinal).FirstOrDefault();
        if(rows.Count<3&&extra!=null)rows.Add(extra);
        return rows.ToArray();
    }

    // The keeper interprets this captain's delivered papers; asking never creates a quote,
    // advances time or reads the destination's counter. A named character, not a price oracle.
    public FreeTavernClue? YuegangClue(bool preferHold)
    {
        var player=world.Observe(Player);
        if(player.Port!="yuegang")return null;
        var ordered=catalog.Goods.OrderBy(g=>g.Id,StringComparer.Ordinal).ToArray();
        var carried=preferHold?ordered.Where(g=>player.Cargo.GetValueOrDefault(g.Id)>0)
            .OrderByDescending(g=>player.Cargo[g.Id]).FirstOrDefault():null;
        var good=carried??ordered.FirstOrDefault(g=>g.Id=="silk")??ordered[0];
        var lead=CompareReports(good.Id).Where(q=>q.BidCents.HasValue)
            .OrderBy(q=>q.AgeAtArrival).ThenBy(q=>q.DaysToPort)
            .ThenByDescending(q=>q.BidCents).ThenBy(q=>q.Port,StringComparer.Ordinal).FirstOrDefault();
        return new("沈照汐",good.Id,good.Name,player.Cargo.GetValueOrDefault(good.Id),carried!=null,lead);
    }

    private DateOnly CalendarDate(int day)
    {
        int year=catalog.StartYear+day/365;
        int dayOfYear=day%365;
        // The rule clock uses 365-day years. Keep display dates aligned by skipping Feb 29.
        return new DateOnly(year,1,1).AddDays(dayOfYear+(DateTime.IsLeapYear(year)&&dayOfYear>=59?1:0));
    }

    public string[] HarborReceipts()
    {
        var p=world.Observe(Player);
        if(p.Port=="")return [];
        return world.Ledger.Reverse().Where(e=>e.Port==p.Port&&e.Day>=world.Day-4&&(e.Kind is "buy" or "sell")).Take(5)
            .Select(e=>$"第 {e.Day} 日　{Name(e.Actor)}{(e.Kind=="buy"?"買進":"賣出")} {CargoName(e.Target)} {e.Units} 件")
            .ToArray();
    }

    public int DaysTo(string port)
    {
        if(!ports.ContainsKey(port))throw new ArgumentException("沒有這個港口",nameof(port));
        var p=world.Observe(Player);
        return p.Port==""?world.RedirectDays(Player,port):world.TravelDays(p.Port,port);
    }

    public Outcome Buy(string good,int n)
    {
        RememberDockStep("buy",good,n);
        return Trade(good,n,true);
    }
    public Outcome Sell(string good,int n)
    {
        RememberDockStep("sell",good,n);
        return Trade(good,n,false);
    }
    private Outcome Trade(string good,int n,bool buy)
    {
        string action=buy?"買進":"賣出";
        var result=world.Apply(new(Player,buy?"buy":"sell",good,n));
        Note(result.Ok?"trade":"blocked",result.Ok
            ?$"{action}{CargoName(good)} {result.Units} 件；{(buy?"支出":"實收")} {Money(result.Cents)}。"
            :$"未能{action}{CargoName(good)}：{Explain(result.Reason)}。");
        FollowRiverTrade(good,buy,result);
        return result;
    }

    public Outcome Refill(int n)
    {
        RememberDockStep("refill",quantity:n);
        var result=world.Apply(new(Player,"refill","",n));
        Note(result.Ok?"refill":"blocked",result.Ok
            ?$"補給裝船，增加 {result.Units} 天；扣款 {Money(result.Cents)}。"
            :$"無法補給：{Explain(result.Reason)}。");
        return result;
    }

    public Outcome SetCourse(string port)
    {
        if(TideChoice!=null)return Outcome.No("tide-choice-required");
        RememberDockStep("course",port);
        bool atSea=world.Observe(Player).Port=="";
        var result=world.Apply(new(Player,atSea?"reroute":"sail",port));
        Note(result.Ok?(atSea?"turn":"departure"):"blocked",result.Ok
            ?$"{(atSea?"改道前往":"離港前往")}{PortName(port)}，尚需 {result.Units} 天。"
            :$"無法啟航：{Explain(result.Reason)}。");
        // A turn back made exactly at the harbor mouth can legally finish without a day passing.
        if(result.Ok&&atSea&&world.Observe(Player).Port is { Length:>0 })
            RecordArrival(port,FollowManilaArrival(port));
        return result;
    }

    public FreeBuyerOffer? Offer=>knownOffer is {} offer?Describe(offer):null;

    // A captain keeps the last physical copy from each buyer. A fresh remote contract does NOT
    // replace it. Days left, route length and our own manifest can be derived even while at sea.
    public FreeBuyerOffer[] Offers()=>SortOwnPapers(papers.Values.Select(Describe));

    // This is a reading order, not a prediction about future movements, cargo prices or supplies.
    // An ETA equal to days left is still valid; the buyer accepts through the stated due day.
    internal static FreeBuyerOffer[] SortOwnPapers(IEnumerable<FreeBuyerOffer> copies)=>copies
        .OrderBy(o=>o.DaysLeft<0?3:o.CanDeliver?0:o.EtaDays<=o.DaysLeft?1:2)
        .ThenBy(o=>o.DaysLeft<0?-o.DaysLeft:o.DaysLeft-o.EtaDays)
        .ThenBy(o=>o.BuyerId,StringComparer.Ordinal)
        .ToArray();

    public bool SelectFirstOffer()=>Offers().FirstOrDefault() is {} first&&SelectOffer(first.BuyerId);

    public bool SelectOffer(string buyerId)
    {
        RememberDockStep("select-offer",buyerId);
        if(!papers.ContainsKey(buyerId))return false;
        selectedBuyer=buyerId;return true;
    }

    private FreeBuyerOffer Describe(BuyerOffer offer)
    {
        var player=world.Observe(Player);
        int remaining=offer.DueDay-world.Day;
        bool local=player.Port==offer.Port;
        int n=player.Cargo.GetValueOrDefault(offer.Good);
        bool ready=local&&remaining>=0&&world.OfferFor(offer.Buyer)==offer&&world.Observe(offer.Buyer).Port==offer.Port&&n>=offer.Units;
        string dispatch=offer.Charter switch {
            "tide"=>"趕潮急收。抵港後只等一天，貨少但加價。",
            "bulk"=>"整批裝艙。多佔艙位，買家在港等七天。",
            "reserve"=>"預留艙位。買家等四天，可以先去別港湊貨。",
            "backhaul"=>"回程順收。留港九天，開價偏低；先比本港櫃檯。",
            "silk-commission"=>"急收生絲。大員只等兩天，可以照單交，也可以在櫃檯賣。",
            "sugar-commission"=>"轉運蔗糖。馬尼拉停五天，來得及繞路才多帶貨。",
            _=>"整批收貨。比過櫃檯，再決定要不要交。"
        };
        return new(offer.Good,CargoName(offer.Good),offer.Units,offer.TotalCents,Name(offer.Buyer),
            OfferDate(offer.PostedDay),OfferDate(offer.DueDay),remaining,offer.Port,PortName(offer.Port),
            local?0:DaysTo(offer.Port),n,remaining<0?"expired":!local?"voyage":ready?"ready":"waiting",ready,
            local&&n>=offer.Units?world.TradePreview(Player,offer.Good,offer.Units).Sell.Cents:null,offer.Buyer,dispatch);
    }

    string OfferDate(int day)=>CalendarDate(day).ToString("yyyy/MM/dd",System.Globalization.CultureInfo.InvariantCulture);

    public Outcome DeliverOffer()
    {
        RememberDockStep("deliver");
        var offer=knownOffer;
        if(offer==null)return Outcome.No("offer-closed");
        var result=world.Apply(new(Player,"buyer-deliver",offer.Id,offer.Units));
        if(result.Ok)
        {
            LastOfferResult=$"{Name(offer.Buyer)}收了{CargoName(offer.Good)} {result.Units} 件，實收 {Money(result.Cents)}。";
            papers.Remove(offer.Buyer);
            buyers[offer.Buyer].DayAtPort(world,offer);
            var fresh=DiscoverAtPort();
            if(knownOffer==null)selectedBuyer=papers.Values.Where(p=>p.DueDay>=world.Day).OrderBy(p=>p.DueDay).FirstOrDefault()?.Buyer??"";
            Note("offer-sold",LastOfferResult+BoardNews(fresh));
            FollowRiverTrade(offer.Good,false,result,bulkPaper:true);
        }
        else Note("blocked",$"未能交貨：{Explain(result.Reason)}。");
        return result;
    }

    private bool CopyPaper(BuyerOffer offer)
    {
        if(offer.DueDay<world.Day||papers.TryGetValue(offer.Buyer,out var existing)&&existing.PostedDay>=offer.PostedDay)return false;
        papers[offer.Buyer]=offer;
        if(knownOffer is not {} current||current.DueDay<world.Day)selectedBuyer=offer.Buyer;
        return true;
    }
    private BuyerOffer[] DiscoverAtPort()
    {
        string here=world.State.Ships[Player].Port;
        if(here=="")return [];
        // The sheet can be copied only from the board where it was posted or from a buyer at its berth.
        return world.LiveOffers().Where(o=>(here==o.PostedAt||(here==o.Port&&world.Observe(o.Buyer).Port==here))&&CopyPaper(o)).ToArray();
    }
    private string BoardNews(BuyerOffer[] fresh)=>fresh.Length switch {
        0=>"",1=>$"{Name(fresh[0].Buyer)}新單：{PortName(fresh[0].Port)}收{CargoName(fresh[0].Good)}。",
        _=>$"碼頭收到 {fresh.Length} 張船單，可在船單簿比較交貨港。"
    };
    private string ExplainMiss(string harbor)
    {
        var missed=papers.Values.Where(o=>o.Port==harbor&&o.DueDay<world.Day&&notedExpiry.Add(o.Id))
            .OrderBy(o=>o.Buyer,StringComparer.Ordinal).ToArray();
        if(missed.Length==0)return "";
        LastOfferResult=string.Join("",missed.Select(o=>
            $"{Name(o.Buyer)}的{CargoName(o.Good)}單已過 {OfferDate(o.DueDay)} 收貨期限；未交的貨仍可照常賣。"));
        return LastOfferResult;
    }

    public void Tick()
    {
        if(TideChoice!=null)return;
        RememberDockStep("tick");
        AdvanceOneDay(false);
    }

    private void AdvanceOneDay(bool survey,bool press=false)
    {
        var before=world.Observe(Player);
        var count=world.Meetings.Count;
        var onBoard=world.LiveOffers();
        AdvanceWorld(survey,press);
        var after=world.Observe(Player);
        LastEvent=null;
        LastEncounter=null;
        var contacts=world.Meetings.Skip(count).Where(x=>x.First==Player||x.Second==Player)
            .Select(x=>x.First==Player?x.Second:x.First).ToHashSet(StringComparer.Ordinal);
        // Only carry sheets already signed at the crossing, never a sheet posted later that day.
        var copiedAtSea=onBoard.Where(o=>contacts.Contains(o.Buyer)&&CopyPaper(o)).ToArray();
        if(contacts.Count>0)LastEncounter=ClassifyCrossing(before,after,contacts,copiedAtSea);
        string dispatch=FollowManilaArrival(after.Port);
        if(before.Port==""&&after.Port!="")
        {
            RecordArrival(after.Port,dispatch);
            return;
        }
        string missed=ExplainMiss(after.Port);
        var fresh=DiscoverAtPort();
        if(LastEncounter is {} meeting)Note("encounter",CrossingReport(meeting));
        else if(missed!=""||fresh.Length>0)Note("offer-news",missed+BoardNews(fresh));
        else if(dispatch!="")Note("manila-packet",dispatch);
        if(!survey)MaybeTideWatch();
    }

    private FreeEncounterHint ClassifyCrossing(View before,View after,HashSet<string> contacts,BuyerOffer[] sheets)
    {
        var quotes=after.Known.Values.Where(q=>contacts.Contains(q.Source)&&q.Port!=after.Port&&
            (!before.Known.TryGetValue(q.Port,out var old)||q.Day>old.Day)).ToArray();
        var course=before.Destination;
        before.Known.TryGetValue(course,out var plan);
        var changes=quotes.SelectMany(q=>after.Cargo.Where(x=>x.Value>0).Select(held=>{
            string good=held.Key;int n=held.Value;
            int bid=q.Bid[good], eta=DaysTo(q.Port), age=world.Day-q.Day;
            int? oldBid=before.Known.TryGetValue(q.Port,out var old)?old.Bid[good]:null;
            long? nominalDelta=oldBid is int oldPrice?(long)(bid-oldPrice)*n:null;
            bool material=false;
            if(eta<=after.Supplies && age+eta<=40 && (oldBid==null||oldBid!=bid))
            {
                // On course: compare with the captain's prior paper. Another port: compare the
                // fresh paper against the old course, after charging for extra days of passage.
                if(q.Port==course&&oldBid is int lastPrice)
                    material=Math.Abs(nominalDelta!.Value)>=Materiality(lastPrice,n);
                else if(q.Port!=course&&plan!=null)
                {
                    int remaining=after.Destination==course?after.Remaining:0;
                    int planBid=plan.Bid[good];
                    long passageDifference=(long)(eta-remaining)*World.SupplyCents;
                    long edge=(long)(bid-planBid)*n-passageDifference;
                    long threshold=Materiality(planBid,n);
                    // The player already had this alternative when its previous paper was
                    // usable and worth a turn. A small refresh updates the notebook quietly.
                    bool previouslyActionable=oldBid is int prior&&old!=null&&world.Day-old.Day+eta<=40&&
                        ((long)prior-planBid)*n-passageDifference>=threshold;
                    material=edge>=threshold&&(!previouslyActionable||Math.Abs(nominalDelta!.Value)>=threshold);
                }
            }
            return new FreeEncounterChange(q.Source,Name(q.Source),q.Port,PortName(q.Port),good,CargoName(good),
                n,bid,oldBid,OfferDate(q.Day),age,age+eta,eta,nominalDelta,q.Port==course,material,
                old==null?null:OfferDate(old.Day),old==null?null:world.Day-old.Day+eta);
        })).OrderByDescending(x=>x.NeedsDecision).ThenByDescending(x=>Math.Abs(x.NominalLotDeltaCents??0))
            .ThenBy(x=>x.AgeNow).ThenBy(x=>x.Port,StringComparer.Ordinal).ThenBy(x=>x.Good,StringComparer.Ordinal).ToArray();
        var offers=sheets.Select(Describe).ToArray();
        string decisionBuyer=offers.Where(o=>o.Held>=o.Units&&o.EtaDays<=after.Supplies&&o.EtaDays<=o.DaysLeft&&
            (!after.Known.TryGetValue(o.Port,out var alternate)||world.Day-alternate.Day+o.EtaDays>14||
                o.TotalCents*100>=(long)alternate.Bid[o.Good]*o.Units*95))
            .OrderBy(o=>o.DaysLeft-o.EtaDays).ThenBy(o=>o.BuyerId,StringComparer.Ordinal).FirstOrDefault()?.BuyerId??"";
        string partner=changes.FirstOrDefault()?.CarrierId??offers.FirstOrDefault()?.BuyerId??
            quotes.OrderByDescending(q=>q.Day).ThenBy(q=>q.Port,StringComparer.Ordinal).FirstOrDefault()?.Source??
            contacts.Order(StringComparer.Ordinal).First();
        return new(partner,Name(partner),changes,offers,decisionBuyer.Length>0||changes.Any(c=>c.NeedsDecision),decisionBuyer);
    }

    private static long Materiality(int baseline,int held)=>Math.Max(20,((long)baseline*held*8+99)/100);

    private string CrossingReport(FreeEncounterHint meeting)
    {
        // Never describe a remote quote as today's market. A held lot comes first, then a new
        // usable charter, then the non-interrupting context of physically seeing another vessel.
        string brief=$"海上遇見{meeting.PartnerName}";
        if(meeting.Changes.FirstOrDefault() is {} q)
        {
            string delta=q.OldBidCents is int old&&old!=q.BidCents
                ?$"，比上張{(q.BidCents>old?"多":"少")} {Money(Math.Abs(q.BidCents-old))}"
                :q.OldBidCents.HasValue?"，價同上張":"";
            string evidence=q.OldDate!=null
                ?$"（舊報 {q.OldDate}；抵港報齡 {q.OldAgeAtArrival} → {q.AgeAtArrival} 日）"
                :$"（抵港報齡 {q.AgeAtArrival} 日）";
            brief+=$"：{q.PortName} {q.Date} 的{q.GoodName}每件收 {Money(q.BidCents)}{delta}{evidence}。";
        }
        else brief+=meeting.NewOffers.Length==0?"，沒有需要調整航路的貨訊。":"。";
        var sheet=meeting.NewOffers.FirstOrDefault(x=>x.BuyerId==meeting.DecisionBuyerId)??meeting.NewOffers.FirstOrDefault();
        if(sheet is {} o)brief+=$"抄到{o.BuyerName}的{o.GoodName}單；{o.PortName}收貨。";
        return brief;
    }

    private void AdvanceWorld(bool survey=false,bool press=false)
    {
        var prior=world.LiveOffers();
        int firstReceipt=world.Ledger.Count;
        bool watchedYuegang=world.State.Ships[Player].Port=="yuegang";
        fleet.Act(world);
        if(watchedYuegang)WatchYuegangDepartures(firstReceipt);
        if(!world.Apply(new(Player,survey?"survey-watch":press?"press-sail":"tick")).Ok)throw new InvalidOperationException("時間沒有前進。");
        if(world.Day<=FirstFreeSailingDay)return;
        foreach(var (id,pilot) in buyers)
        {
            pilot.ClearArrivingCargo(world);
            pilot.DayAtPort(world,prior.FirstOrDefault(p=>p.Buyer==id));
        }
    }

    private void RecordArrival(string port,string dispatch)
    {
        pressedOnThisVoyage=0;
        bool newPort=visits.All(v=>v.Port!=port);
        visits.Add(new(port,PortName(port),world.Day));
        string marketNews=ExplainMiss(port);
        var learned=DiscoverAtPort();
        var arrivals=papers.Values.Where(o=>o.Port==port&&world.Day<=o.DueDay)
            .OrderBy(o=>o.Buyer,StringComparer.Ordinal).ToArray();
        if(arrivals.Length>0)marketNews+=$"此港可交船單：{string.Join("、",arrivals.Select(o=>$"{CargoName(o.Good)} {o.Units} 件"))}。";
        if(learned.Any(o=>o.Port!=port))marketNews+=BoardNews(learned);
        LastEvent=new("arrival",dispatch+(newPort
            ?$"第一次靠泊{PortName(port)}。在地貨：{ports[port].Specialty}，可讀已送達的商情。"
            :$"抵達{PortName(port)}。可交易、整補，或找下一條商路。")+marketNews,world.Day);
    }

    private void Note(string kind,string text)=>LastEvent=new(kind,text,world.Day);

    private static string Explain(string reason)=>reason switch {
        "at-sea"=>"海上不能操作港口櫃檯", "quantity"=>"件數至少為一", "stock"=>"港口存貨不足，其他商船也在買",
        "quota"=>"超過本交易窗的剩餘額度", "capacity"=>"貨艙空位不夠", "cash"=>"現金不足",
        "cargo"=>"船上沒有足夠貨物", "supplies"=>"存糧撐不到那個港", "supplies-limit"=>"船上最多裝 120 天補給",
        "offer-closed"=>"船單已結清或逾期", "offer-berth"=>"需停在指定交貨港", "offer-wait"=>"買家還未靠泊",
        "offer-cargo"=>"船上貨物不足，必須整批交付", "offer-lot"=>"買家只收整批", "offer-room"=>"買家貨艙不足",
        "route"=>"已在這個港或走同一條航線", "port"=>"找不到港口", "good"=>"找不到這項貨物", _=>reason
    };
    private static string Money(long cents)=>(cents/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);

    // Phase is sub-day screen interpolation, not an extra simulation update. Follow the
    // actual active safe passage and its waypoints; no straight-line shortcut through land.
    public FreeShip[] Ships(double phase)
    {
        phase=Math.Clamp(phase,0,1);
        return world.Actors.Select(id=>{
            var s=world.State.Ships[id];
            if(s.Port!="")
            {
                var at=Point(s.Port);
                return new FreeShip(id,Name(id),s.Port,"",at.Lat,at.Lon,0,id==Player);
            }
            var passage=s.Path[0];
            var path=geometry[(passage.A,passage.B)];
            double f=(s.LegDay+phase)/passage.Days;
            double start=passage.Start/1_000_000d;
            double end=passage.End/1_000_000d;
            double position=start+(end-start)*f;
            var (point,heading)=path.At(position,end>=start);
            return new FreeShip(id,Name(id),"",s.Destination,point.Lat,point.Lon,heading,id==Player);
        }).ToArray();
    }

    public FreePoint[] ActiveCourse(double phase=0)
    {
        var s=world.State.Ships[Player];
        if(s.Port!="")return [];
        var course=new List<FreePoint>();
        for(int i=0;i<s.Path.Count;i++)
        {
            var leg=s.Path[i];
            var g=geometry[(leg.A,leg.B)];
            double from=leg.Start/1_000_000d,to=leg.End/1_000_000d;
            if(i==0)from+=(to-from)*(s.LegDay+Math.Clamp(phase,0,1))/leg.Days;
            foreach(var point in g.Between(from,to))
                if(course.Count==0||course[^1]!=point)course.Add(point);
        }
        return course.ToArray();
    }

    private sealed class RouteGeometry
    {
        readonly FreePoint[] points;
        readonly double[] distance;
        public RouteGeometry(FreePoint[] points)
        {
            this.points=points;
            distance=new double[points.Length];
            for(int i=1;i<points.Length;i++)
            {
                var a=points[i-1];var b=points[i];
                distance[i]=distance[i-1]+Math.Sqrt(Math.Pow(b.Lat-a.Lat,2)+Math.Pow((b.Lon-a.Lon)*Scale(a,b),2));
            }
        }
        public (FreePoint Point,double Heading) At(double fraction,bool eastbound)
        {
            double t=Math.Clamp(fraction,0,1)*distance[^1];
            int segment=1;
            while(segment<points.Length-1&&(distance[segment]<t||
                (eastbound&&distance[segment]==t)))segment++;
            var a=points[segment-1];var b=points[segment];
            var width=distance[segment]-distance[segment-1];
            double f=width>0?(t-distance[segment-1])/width:0;
            double heading=Math.Atan2((b.Lon-a.Lon)*Scale(a,b),b.Lat-a.Lat)*180/Math.PI;
            if(!eastbound)heading+=180;
            return(new(a.Lat+(b.Lat-a.Lat)*f,a.Lon+(b.Lon-a.Lon)*f),(heading+360)%360);
        }
        public IEnumerable<FreePoint> Between(double from,double to)
        {
            yield return At(from,to>=from).Point;
            if(to>=from)
            {
                for(int i=1;i<points.Length-1;i++)
                    if(distance[i]>from*distance[^1]&&distance[i]<to*distance[^1])yield return points[i];
            }
            else
            {
                for(int i=points.Length-2;i>0;i--)
                    if(distance[i]<from*distance[^1]&&distance[i]>to*distance[^1])yield return points[i];
            }
            yield return At(to,to>=from).Point;
        }

        private static double Scale(FreePoint a,FreePoint b)=>Math.Cos((a.Lat+b.Lat)/2*Math.PI/180);
    }
}
