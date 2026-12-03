using System.Globalization;
using Voyage.Data;

namespace Voyage.Core;

public sealed record BuyerTerms(string Port,string Good,int UnitCents,int WaitDays);
internal sealed record BuyerOffer(string Buyer,string PostedAt,string Port,string Good,int Units,int UnitCents,int PostedDay,int DueDay)
{
    internal long TotalCents => (long)Units*UnitCents;
    internal string Id => PostedDay.ToString(CultureInfo.InvariantCulture);
}

public sealed partial class World
{
    BuyerOffer? ActiveBuyerOffer => State.BuyerOffer;
    private const string CoastalBuyer="coast2";
    internal BuyerOffer? CoastalOffer => ActiveBuyerOffer;

    Outcome PostBuyerOffer(Order order,ShipState buyer)
    {
        var terms=order.Offer;
        if(!coastalOffers||order.Actor!=CoastalBuyer||terms is null||ActiveBuyerOffer!=null) return Outcome.No("offer");
        if(buyer.Port==""||buyer.Port==terms.Port||!ports.ContainsKey(terms.Port)||!goods.ContainsKey(terms.Good))
            return Outcome.No("port");
        if(terms.UnitCents<1||terms.WaitDays is < 1 or > 10) return Outcome.No("offer");
        if(order.Quantity>buyer.Capacity-buyer.Cargo.Values.Sum())return Outcome.No("capacity");
        int days=TravelDays(buyer.Port,terms.Port);
        if(days>buyer.Supplies)return Outcome.No("supplies");
        var offer=new BuyerOffer(order.Actor,buyer.Port,terms.Port,terms.Good,order.Quantity,terms.UnitCents,Day,Day+days+terms.WaitDays);
        if(buyer.Cash<offer.TotalCents)return Outcome.No("cash");
        // The cash sits in escrow and this much of the buyer's hold is reserved until a single whole-lot handover.
        buyer.Cash-=offer.TotalCents;
        State.BuyerOffer=offer;
        Log(order.Actor,"offer-open",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
        return Outcome.Yes(offer.Units,offer.TotalCents);
    }

    int OfferReservedSpace(string actor) => ActiveBuyerOffer is {} offer && offer.Buyer==actor ? offer.Units : 0;

    Outcome AcceptBuyerOffer(Order order,ShipState seller)
    {
        if(order.Actor!="player"||ActiveBuyerOffer is not {} offer||order.Target!=offer.Id) return Outcome.No("offer-closed");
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
        State.BuyerOffer=null;
        Log(order.Actor,"offer-sale",seller.Port,offer.Good,offer.Units,offer.TotalCents);
        Log(offer.Buyer,"offer-cargo",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
        return Outcome.Yes(offer.Units,offer.TotalCents);
    }

    void ExpireBuyerOffer()
    {
        if(ActiveBuyerOffer is not {} offer||Day<=offer.DueDay)return;
        var buyer=State.Ships[offer.Buyer];
        buyer.Cash+=offer.TotalCents;
        State.BuyerOffer=null;
        Log(offer.Buyer,"offer-refund",buyer.Port,offer.Good,offer.Units,offer.TotalCents);
    }
}

/// <summary>The free-sailing charter replaces one coastal pilot, not the simulation or tutorial roster.
/// After each procurement, the buyer carries the goods onward and clears them through the regular market.</summary>
internal sealed class CoastalOfferPilot
{
    internal const string Actor="coast2";
    private sealed record Leg(string From,string To,string Good,int Units,int BasePercent,int Wait);
    private static readonly Leg[] Route=[
        new("yuegang","tayouan","silk",4,115,2),
        new("tayouan","manila","sugar",5,112,5),
        new("manila","nagasaki","rice",5,98,3),
        new("nagasaki","macau","copper",4,95,4),
        new("macau","hoian","porcelain",4,100,2),
        new("hoian","yuegang","agarwood",3,92,4)
    ];
    private readonly Dictionary<string,int> baseCents;

    internal CoastalOfferPilot(Catalog catalog)=>baseCents=catalog.Goods.ToDictionary(g=>g.Id,g=>g.BaseCents);
    internal static bool Fits(Catalog c)=>Route.All(l=>c.Ports.Any(p=>p.Id==l.From)&&c.Goods.Any(g=>g.Id==l.Good));

    internal void Prepare(World world)=>Sail(world,Route[0].From);

    internal void DayAtPort(World world,BuyerOffer? previous)
    {
        var buyer=world.Observe(Actor);
        if(buyer.Port=="")return;
        if(world.CoastalOffer!=null)return;
        var leg=Route.Single(l=>l.From==buyer.Port);
        if(previous is {} offer && offer.Port==buyer.Port)
        {
            // With the ship actually at the delivery berth, liquidate its earlier cargo before taking
            // this port's lot. If nobody delivered, try the public counter with the refunded silver.
            ClearOtherCargo(world,offer.Good);
            if(world.Day>offer.DueDay)
            {
                int n=Math.Min(offer.Units,world.TradePreview(Actor,offer.Good,1).MaxBuy);
                // Don't chase an overpriced fallback; never spend more per lot than its signed ceiling.
                while(n>0&&world.TradePreview(Actor,offer.Good,n).Buy.Cents>(long)n*offer.UnitCents)n--;
                if(n>0)world.Apply(new(Actor,"buy",offer.Good,n));
            }
        }
        else if(previous==null)
        {
            // This is also the retry path if weather-lengthened travel or available silver stalled departure.
            // A retained purchased lot remains aboard until a genuinely different harbor receives it.
            var stale=world.PilotNotebook(Actor).Origin;
            if(stale!=buyer.Port)ClearOtherCargo(world,"");
        }
        if(!ReadyToSail(world,leg.To))return;
        var funded=world.Observe(Actor);
        int units=Math.Min(leg.Units,funded.Capacity-funded.Cargo.Values.Sum());
        int unit=Math.Max(1,baseCents[leg.Good]*leg.BasePercent/100);
        if(units>0) world.Apply(new(Actor,"buyer-offer",leg.Good,units,Offer:new(leg.To,leg.Good,unit,leg.Wait)));
        // If the buyer cannot afford the bid, it still uses its chart and keeps trading at ordinary ports.
        world.Apply(new(Actor,"sail",leg.To));
    }

    internal void ClearArrivingCargo(World world)
    {
        if(world.CoastalOffer is {} offer && world.Observe(Actor).Port==offer.Port)
            ClearOtherCargo(world,offer.Good);
    }

    static void ClearOtherCargo(World world,string keep)
    {
        foreach(var pair in world.Observe(Actor).Cargo.OrderBy(p=>p.Key,StringComparer.Ordinal))
            if(pair.Key!=keep)world.Apply(new(Actor,"sell",pair.Key,pair.Value));
    }

    static bool ReadyToSail(World world,string to)
    {
        var ship=world.Observe(Actor);
        int need=world.TravelDays(ship.Port,to)-ship.Supplies;
        return need<=0||world.Apply(new(Actor,"refill","",need)).Ok;
    }

    static void Sail(World world,string to)
    {
        if(ReadyToSail(world,to))world.Apply(new(Actor,"sail",to));
    }
}
