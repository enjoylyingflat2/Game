using System.Collections.ObjectModel;
using System.Text;
using Voyage.Data;

namespace Voyage.Core;

public sealed record Order(string Actor,string Kind,string Target="",int Quantity=1,int Version=-1,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] BuyerTerms? Offer=null);
public sealed record Outcome(bool Ok,string Reason,int Units=0,long Cents=0)
{
    internal static Outcome No(string reason) => new(false,reason);
    internal static Outcome Yes(int n=0,long cents=0) => new(true,"ok",n,cents);
}
public sealed record Quote(string Port,int Day,string Source,IReadOnlyDictionary<string,int> Ask,IReadOnlyDictionary<string,int> Bid);
public sealed record View(string Id,string Port,string Destination,int Remaining,long Cash,int Capacity,
    IReadOnlyDictionary<string,int> Cargo,IReadOnlyDictionary<string,Quote> Known,int Supplies);
public sealed record Entry(int Day,string Actor,string Kind,string Port,string Target,int Units,long Cents);
public sealed record Estimate(int Days,int QuoteDay,string Source,long BuyCents,long ExpectedSale,long SailingCost,long NetCents);
public sealed record Meeting(int Day,string First,string Second);

// Save DTOs have no public path from the policy view; mutable state belongs to the rule engine.
internal sealed class MarketState
{
    public int Version {get;set;}
    public Dictionary<string,int> Stock {get;set;} = new();
    public Dictionary<string,int> Recovery {get;set;} = new();
    public Dictionary<string,Quote> Known {get;set;} = new();
}
internal sealed record Passage(string A,string B,int Start,int End,int Days);
internal sealed class ShipState
{
    public Dictionary<string,int> PilotCalls {get;set;}=new();
    public string PilotOrigin {get;set;}="";
    public int PilotLastDecision {get;set;}=-1;
    public string Port {get;set;}="";
    public string Origin {get;set;}="";
    public string Destination {get;set;}="";
    public List<Passage> Path {get;set;}=new();
    public int LegDay {get;set;}
    public int Duration {get;set;}
    public int Remaining {get;set;}
    public int Supplies {get;set;}=60;
    public int Capacity {get;set;}
    public long Cash {get;set;}
    public Dictionary<string,int> Cargo {get;set;}=new();
    public Dictionary<string,Quote> Known {get;set;}=new();
    public Dictionary<string,int> Halls {get;set;}=new();
    public Dictionary<string,int> Purchased {get;set;}=new();
}
internal sealed class WorldState
{
    public int Day {get;set;}
    public int Seed {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,BuyerOffer>? BuyerOffers {get;set;}
    public Dictionary<string,ShipState> Ships {get;set;}=new();
    public Dictionary<string,MarketState> Markets {get;set;}=new();
    public Dictionary<string,uint> Streams {get;set;}=new();
    public List<Entry> Ledger {get;set;}=new();
    public List<Meeting> Meetings {get;set;}=new();
}
public static class WorldResources
{
    public static string DefaultJson()
    {
        using var stream=typeof(WorldResources).Assembly.GetManifestResourceStream("Voyage.world.json") ?? throw new InvalidOperationException("缺少切片資料");
        using var reader=new StreamReader(stream,Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
public static class MarketRules
{
    // Area under clamp(sqrt(T/s), .4, 2), integrated per stock interval.
    public static int Unit(int baseCents,int multiplier,int target,int lowStock,bool buy)
    {
        if(baseCents<1 || multiplier<1 || target<1 || lowStock<0) throw new ArgumentOutOfRangeException();
        double Primitive(double s)
        {
            double lo=target*.25,hi=target*6.25;
            if(s<=lo) return 2*s;
            if(s<=hi) return 2*Math.Sqrt(target*s)-target*.5;
            return 4.5*target+.4*(s-hi);
        }
        long raw=(long)baseCents*multiplier;
        static int Rounded(long numer,long denom)=>checked((int)Math.Max(1,(numer+denom/2)/denom));
        int ask;
        if(4L*(lowStock+1)<=target) ask=Rounded(2*raw,1000);
        else if(4L*lowStock>=25L*target) ask=Rounded(2*raw,5000);
        else if(4L*lowStock>=target&&4L*(lowStock+1)<=25L*target)
        {
            // Rationalized exact primitive difference: no cancellation for two close square roots.
            double area=2*Math.Sqrt(target)/(Math.Sqrt(lowStock+1d)+Math.Sqrt(lowStock));
            ask=checked((int)Math.Max(1,Math.Round(area*raw/1000,MidpointRounding.AwayFromZero)));
        }
        else ask=checked((int)Math.Max(1,Math.Round((Primitive(lowStock+1d)-Primitive(lowStock))*raw/1000,MidpointRounding.AwayFromZero)));
        return buy?ask:(int)((long)ask*9/10);
    }
}
