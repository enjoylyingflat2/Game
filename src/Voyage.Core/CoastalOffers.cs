using System.Globalization;
using Voyage.Data;

namespace Voyage.Core;

public sealed record BuyerTerms(string Port,string Good,int UnitCents,int WaitDays,string Charter="lot");
internal sealed record BuyerOffer(string Buyer,string PostedAt,string Port,string Good,int Units,int UnitCents,
    int PostedDay,int DueDay,string Charter)
{
    internal long TotalCents => (long)Units*UnitCents;
    internal string Id => Buyer+"/"+PostedDay.ToString(CultureInfo.InvariantCulture);
}

public sealed partial class World
{
    internal BuyerOffer? OfferFor(string buyer)=>State.BuyerOffers?.GetValueOrDefault(buyer);
    internal BuyerOffer? CoastalOffer=>OfferFor(CoastalOfferPilot.First); // Initial ferry, also used by the old single-buyer fixture.
    internal BuyerOffer[] LiveOffers()=>State.BuyerOffers?.Values.OrderBy(x=>x.Buyer,StringComparer.Ordinal).ToArray()??[];

    Outcome PostBuyerOffer(Order order,ShipState buyer)
    {
        var terms=order.Offer;
        if(!coastalOffers||!CoastalOfferPilot.IsBuyer(order.Actor)||terms is null||OfferFor(order.Actor)!=null)return Outcome.No("offer");
        if(buyer.Port==""||buyer.Port==terms.Port||!ports.ContainsKey(terms.Port)||!goods.ContainsKey(terms.Good)||order.Target!=terms.Good)
            return Outcome.No("port");
        if(terms.UnitCents<1||terms.WaitDays is < 1 or > 10)return Outcome.No("offer");
        if(order.Quantity>buyer.Capacity-buyer.Cargo.Values.Sum())return Outcome.No("capacity");
        int days=TravelDays(buyer.Port,terms.Port);
        if(days>buyer.Supplies)return Outcome.No("supplies");
        var offer=new BuyerOffer(order.Actor,buyer.Port,terms.Port,terms.Good,order.Quantity,terms.UnitCents,Day,Day+days+terms.WaitDays,terms.Charter);
        if(buyer.Cash<offer.TotalCents)return Outcome.No("cash");
        buyer.Cash-=offer.TotalCents;
        (State.BuyerOffers??=new()).Add(order.Actor,offer);
        Log(order.Actor,"offer-open",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
        return Outcome.Yes(offer.Units,offer.TotalCents);
    }

    int OfferReservedSpace(string actor)=>OfferFor(actor)?.Units??0;
    void Close(BuyerOffer offer)
    {
        var active=State.BuyerOffers!;
        active.Remove(offer.Buyer);
        if(active.Count==0)State.BuyerOffers=null;
    }

    Outcome AcceptBuyerOffer(Order order,ShipState seller)
    {
        if(order.Actor!="player"||State.BuyerOffers?.Values.FirstOrDefault(o=>o.Id==order.Target) is not {} offer)return Outcome.No("offer-closed");
        if(seller.Port!=offer.Port)return Outcome.No("offer-berth");
        var buyer=State.Ships[offer.Buyer];
        if(buyer.Port!=offer.Port)return Outcome.No("offer-wait");
        if(order.Quantity!=offer.Units)return Outcome.No("offer-lot");
        int held=seller.Cargo.GetValueOrDefault(offer.Good);
        if(held<offer.Units)return Outcome.No("offer-cargo");
        if(buyer.Capacity-buyer.Cargo.Values.Sum()<offer.Units)return Outcome.No("offer-room");
        if(held==offer.Units)seller.Cargo.Remove(offer.Good);
        else seller.Cargo[offer.Good]=held-offer.Units;
        buyer.Cargo[offer.Good]=buyer.Cargo.GetValueOrDefault(offer.Good)+offer.Units;
        seller.Cash+=offer.TotalCents;
        Close(offer);
        Log(order.Actor,"offer-sale",seller.Port,offer.Good,offer.Units,offer.TotalCents);
        Log(offer.Buyer,"offer-cargo",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
        return Outcome.Yes(offer.Units,offer.TotalCents);
    }

    void ExpireBuyerOffer()
    {
        foreach(var offer in LiveOffers())
        {
            if(Day<=offer.DueDay)continue;
            var buyer=State.Ships[offer.Buyer];
            buyer.Cash+=offer.TotalCents;
            Close(offer);
            Log(offer.Buyer,"offer-refund",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
        }
    }
}

/// <summary>Two physical buyers in free sailing only. A charter is a cash- and hold-backed promise,
/// not a new stockpile. Route plans use the chart and the buyer's own dated quotes, never a remote counter.</summary>
internal sealed class CoastalOfferPilot
{
    internal const string First="coast2",Second="coast4";
    internal static bool IsBuyer(string actor)=>actor==First||actor==Second;
    private sealed record Leg(string To,string Good,int Units,int Unit,int Wait,string Charter);
    private readonly Catalog catalog;
    private readonly string actor;
    private int issued;
    private readonly Queue<string> lastGoods=new(),lastPorts=new();

    internal CoastalOfferPilot(Catalog catalog,string actor){this.catalog=catalog;this.actor=actor;}
    internal static bool Fits(Catalog c)=>new[]{"yuegang","tayouan","macau","manila"}.All(id=>c.Ports.Any(p=>p.Id==id))
        &&new[]{"silk","sugar","rice","camphor","porcelain","copper","agarwood","deerskin"}.All(id=>c.Goods.Any(g=>g.Id==id));

    internal void Prepare(World w)
    {
        if(Ready(w,"yuegang"))w.Apply(new(actor,"sail","yuegang"));
    }

    // Stateless named streams: rerendering, looking at a board or adding another pilot cannot perturb this deck.
    private int Draw(World w,string stream,int ordinal,int size)
    {
        uint x=unchecked(2166136261u^(uint)w.PilotSeed);
        foreach(char c in "free-charter/"+actor+"/"+stream)x=unchecked((x^c)*16777619u);
        x=unchecked(x+((uint)ordinal+1)*0x9e3779b9u);x^=x>>16;
        x=unchecked(x*0x85ebca6bu);x^=x>>13;x=unchecked(x*0xc2b2ae35u);x^=x>>16;
        return (int)(((ulong)x*(uint)size)>>32);
    }
    private static void Remember(Queue<string> q,string value)
    {
        q.Enqueue(value);if(q.Count>2)q.Dequeue();
    }

    private Leg NextLeg(World w,View buyer)
    {
        int Base(string good)=>catalog.Goods.Single(g=>g.Id==good).BaseCents;
        // The known smoke seed retains the original two settled examples. It is not the repeating cycle.
        if(actor==First&&w.PilotSeed==FreeVoyage.DefaultSeed)
        {
            if(issued==0&&buyer.Port=="yuegang")return new("tayouan","silk",4,Base("silk")*115/100,2,"silk-commission");
            if(issued==1&&buyer.Port=="tayouan")return new("manila","sugar",5,Base("sugar")*112/100,5,"sugar-commission");
        }

        var neighbors=catalog.Lanes.Where(l=>l.From==buyer.Port||l.To==buyer.Port)
            .Select(l=>l.From==buyer.Port?l.To:l.From).ToHashSet(StringComparer.Ordinal);
        var candidates=catalog.Ports.Select(p=>p.Id).Where(p=>p!=buyer.Port)
            .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        var fresh=candidates.Where(p=>!lastPorts.Contains(p)).ToArray();
        if(fresh.Length>0)candidates=fresh;
        // A feeder usually uses adjacent lanes; a through charter can bypass an intermediate port.
        var close=candidates.Where(neighbors.Contains).ToArray();
        if(close.Length>0&&Draw(w,"distance",issued,4)!=0)candidates=close;
        string to=candidates[Draw(w,"destination",issued,candidates.Length)];
        // The other line offers a visibly different departure at the common opening quay.
        if(actor==Second&&issued==0&&buyer.Port=="yuegang"&&w.OfferFor(First) is {} first)
            to=first.Port=="macau"?"tayouan":"macau";

        int type=(issued+Draw(w,"purpose",0,4)+(actor==Second?2:0))%4;
        // Distinct businesses: the ferry handles compact higher-value parcels; the coaster buys bulk cargoes.
        string[] preferred=actor==First ? ["silk","porcelain","copper","agarwood","deerskin"] :
            ["rice","sugar","camphor","deerskin","copper"];
        var available=preferred.Where(g=>!lastGoods.Contains(g)).ToArray();
        if(actor==Second&&issued==0&&w.OfferFor(First) is {} issuer)
            available=available.Where(g=>g!=issuer.Good).ToArray();
        var local=buyer.Known[buyer.Port];
        // Pick among the products comparatively affordable here. Only this harbor's own dated quote is used.
        var ordered=available.OrderBy(g=>(long)local.Ask[g]*1000/Base(g)).ThenBy(g=>g,StringComparer.Ordinal).ToArray();
        string good=ordered[Draw(w,"cargo",issued,Math.Min(3,ordered.Length))];
        int noise=Draw(w,"spread",issued,9), extra=Draw(w,"volume",issued,2);
        var (qty,percent,wait,kind)=type switch {
            0=>(2+extra,127+noise,1,"tide"),
            1=>(5+extra,101+noise,7,"bulk"),
            2=>(3+extra,111+noise,4,"reserve"),
            _=>(3+extra,91+noise,9,"backhaul")
        };
        // Unit ceiling based on actual local ask; costly speculative bids and lowball backhauls both exist.
        return new(to,good,qty,Math.Max(1,local.Ask[good]*percent/100),wait,kind);
    }

    internal void DayAtPort(World w,BuyerOffer? previous)
    {
        var buyer=w.Observe(actor);
        if(buyer.Port==""||w.OfferFor(actor)!=null)return;
        if(previous is {} offer&&offer.Port==buyer.Port)
        {
            if(w.Day>offer.DueDay)
            {
                int n=Math.Min(offer.Units,w.TradePreview(actor,offer.Good,1).MaxBuy);
                while(n>0&&w.TradePreview(actor,offer.Good,n).Buy.Cents>(long)n*offer.UnitCents)n--;
                if(n>0)w.Apply(new(actor,"buy",offer.Good,n));
            }
        }
        else if(w.PilotNotebook(actor).Origin!=buyer.Port)ClearCargo(w);
        var leg=NextLeg(w,w.Observe(actor));
        if(!Ready(w,leg.To))return;
        var funded=w.Observe(actor);
        // Leave money for the following passage instead of locking the buyer's final silver in a signed bid.
        long available=Math.Max(0L,funded.Cash-30L*World.SupplyCents);
        int basic=catalog.Goods.Single(g=>g.Id==leg.Good).TargetStock*12/100;
        int units=(int)Math.Min(Math.Min(leg.Units,Math.Min(basic,funded.Capacity-funded.Cargo.Values.Sum())),available/leg.Unit);
        if(units>0&&w.Apply(new(actor,"buyer-offer",leg.Good,units,Offer:new(leg.To,leg.Good,leg.Unit,leg.Wait,leg.Charter))).Ok)
        {
            issued++;Remember(lastGoods,leg.Good);Remember(lastPorts,buyer.Port);
        }
        w.Apply(new(actor,"sail",leg.To));
    }

    internal void ClearArrivingCargo(World w)
    {
        if(w.OfferFor(actor) is {} offer&&w.Observe(actor).Port==offer.Port)ClearCargo(w);
    }
    private void ClearCargo(World w)
    {
        foreach(var pair in w.Observe(actor).Cargo.OrderBy(p=>p.Key,StringComparer.Ordinal))
            w.Apply(new(actor,"sell",pair.Key,pair.Value));
    }
    private bool Ready(World w,string to)
    {
        var ship=w.Observe(actor);
        int need=w.TravelDays(ship.Port,to)-ship.Supplies;
        return need<=0||w.Apply(new(actor,"refill","",need)).Ok;
    }
}
