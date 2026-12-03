using System.Collections.ObjectModel;
using Voyage.Data;
namespace Voyage.Core;

public sealed partial class World
{
    void TakeSnapshot(string port)
    {
        var m=State.Markets[port];var a=new Dictionary<string,int>();var b=new Dictionary<string,int>();
        foreach(var g in goods.Values)
        {
            int s=m.Stock[g.Id],mul=ports[port].Market[g.Id];
            a[g.Id]=MarketRules.Unit(g.BaseCents,mul,g.TargetStock,Math.Max(0,s-1),true);
            b[g.Id]=MarketRules.Unit(g.BaseCents,mul,g.TargetStock,s,false);
        }
        m.Known[port]=new(port,Day,port, new ReadOnlyDictionary<string,int>(a),new ReadOnlyDictionary<string,int>(b));
    }
    static void Share(Dictionary<string,Quote> to,IEnumerable<Quote> incoming,string? carrier)
    {
        foreach(var q in incoming)
            if(!to.TryGetValue(q.Port,out var existing)||existing.Day<q.Day) to[q.Port]=carrier is null?q:q with{Source=carrier};
    }
    void DockExchange(string id,ShipState s)
    {
        var m=State.Markets[s.Port];
        Share(m.Known,s.Known.Values,id);Share(s.Known,m.Known.Values,null);
        // Direct observation is dated once per day. No continuously updated global screen.
        s.Known[s.Port]=m.Known[s.Port];
    }
    const int Span=1_000_000;
    static int At(Passage leg,int elapsed)=>leg.Start+(int)(((long)leg.End-leg.Start)*elapsed/leg.Days);
    static Passage Full(RouteLeg leg)
    {
        bool forward=string.CompareOrdinal(leg.From,leg.To)<0;
        return forward?new(leg.From,leg.To,0,Span,leg.Days):new(leg.To,leg.From,Span,0,leg.Days);
    }
    List<Passage> ToPortFromSea(ShipState ship,string dest)
    {
        var leg=ship.Path[0];int pos=At(leg,ship.LegDay);
        var lane=catalog.Lanes.First(x=>(x.From==leg.A&&x.To==leg.B)||(x.From==leg.B&&x.To==leg.A));
        List<Passage> Via(string endpoint,int mark)
        {
            var path=new List<Passage>();
            int full=(endpoint==lane.To?lane.ForwardDays:lane.ReturnDays)[Month-1];
            int days=(int)(((long)Math.Abs(pos-mark)*full+Span-1)/Span);
            if(days>0)path.Add(new(leg.A,leg.B,pos,mark,days));
            path.AddRange(catalog.Route(endpoint,dest,Month).Select(Full));
            return path;
        }
        var viaA=Via(leg.A,0);var viaB=Via(leg.B,Span);
        return viaA.Sum(x=>x.Days)<=viaB.Sum(x=>x.Days)?viaA:viaB;
    }
    public int RedirectDays(string actor,string to)
    {
        var s=State.Ships[actor];
        if(!ports.ContainsKey(to))throw new ArgumentException("未知目的港",nameof(to));
        if(s.Port!="")return TravelDays(s.Port,to);
        return s.Destination==to?s.Remaining:ToPortFromSea(s,to).Sum(x=>x.Days);
    }
    Outcome Depart(string actor,ShipState s,string dest,bool reroute)
    {
        if(!ports.ContainsKey(dest))return Outcome.No("port");
        if(OfferFor(actor) is {} offer&&
            (reroute||dest!=offer.Port||s.Port!=offer.PostedAt))return Outcome.No("offer-itinerary");
        if(reroute && (s.Port!=""||dest==s.Destination))return Outcome.No("route");
        if(!reroute && (s.Port==""||dest==s.Port))return Outcome.No("route");
        var path=reroute?ToPortFromSea(s,dest):catalog.Route(s.Port,dest,Month).Select(Full).ToList();
        int d=path.Sum(x=>x.Days);
        if(d>s.Supplies)return Outcome.No("supplies");
        if(!reroute){DockExchange(actor,s);s.Origin=s.Port;}
        Log(actor,reroute?"reroute":"sail",s.Origin,dest,d,0);
        if(d==0){s.Port=dest;s.Origin="";s.Destination="";s.Duration=s.Remaining=0;s.Path.Clear();s.LegDay=0;DockExchange(actor,s);Log(actor,"arrive",dest,"",1,0);return Outcome.Yes();}
        s.Port="";s.Destination=dest;s.Duration=d;s.Remaining=d;s.Path=path;s.LegDay=0;
        return Outcome.Yes(d);
    }
    void Advance(string? watching=null,string? pressing=null)
    {
        State.Day++;
        ExpireBuyerOffer();
        foreach(var (p,m) in State.Markets)
        {
            foreach(var g in goods.Values)
            {
                // Carry the fractional 7% across days, including small deficits.
                int delta=g.TargetStock-m.Stock[g.Id],carry=m.Recovery[g.Id];
                if(delta==0 || Math.Sign(carry)!=Math.Sign(delta))carry=0;
                int amount=delta*7+carry,move=amount/100;m.Recovery[g.Id]=amount%100;
                m.Stock[g.Id]+=move;
            }
            m.Version++; TakeSnapshot(p);
        }
        var afloat=Actors.Where(id=>State.Ships[id].Port=="").ToArray();
        var motion=new Dictionary<string,(Passage Edge,int Before,int After)>();
        foreach(var id in afloat)
        {
            var s=State.Ships[id];var edge=s.Path[0];int before=At(edge,s.LegDay);
            s.Supplies--;
            if(id==watching){motion.Add(id,(edge,before,before));continue;}
            int covered=id==pressing?2:1;
            if(id==pressing)s.Supplies-=2;
            s.LegDay+=covered;s.Remaining-=covered;motion.Add(id,(edge,before,At(edge,s.LegDay)));
            if(s.LegDay==edge.Days){s.Path.RemoveAt(0);s.LegDay=0;}
        }
        // Two boats must actually cross on the same sea lane, not merely share an itinerary name.
        for(int i=0;i<afloat.Length;i++)for(int j=i+1;j<afloat.Length;j++)
        {
            var ma=motion[afloat[i]];var mb=motion[afloat[j]];
            if(ma.Edge.A!=mb.Edge.A||ma.Edge.B!=mb.Edge.B||Math.Sign(ma.After-ma.Before)==Math.Sign(mb.After-mb.Before))continue;
            int before=ma.Before-mb.Before,after=ma.After-mb.After;
            if(before==0||(after!=0&&Math.Sign(before)==Math.Sign(after)))continue;
            var a=State.Ships[afloat[i]];var b=State.Ships[afloat[j]];
            Share(a.Known,b.Known.Values,afloat[j]);Share(b.Known,a.Known.Values,afloat[i]);
            State.Meetings.Add(new(Day,afloat[i],afloat[j]));
        }
        foreach(var id in Actors)
        {
            var s=State.Ships[id];
            if(Day%5==0)s.Purchased.Clear();
            if(s.Port==""&&s.Remaining==0)
            {
                s.Port=s.Destination;s.Origin="";s.Destination="";s.Duration=0;
                Log(id,"arrive",s.Port,"",1,0);
            }
        }
        // First register every delivery, then distribute the same port board to everyone who is there.
        // An arriving ship's message must not take an extra day just because its actor ID was iterated last.
        foreach(var id in Actors)
        {
            var s=State.Ships[id]; if(s.Port!="")Share(State.Markets[s.Port].Known,s.Known.Values,id);
        }
        foreach(var id in Actors)
        {
            var s=State.Ships[id]; if(s.Port!="")DockExchange(id,s);
        }
    }
}
