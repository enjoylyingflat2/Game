using Voyage.Data;

namespace Voyage.Core;

public readonly record struct FreePoint(double Lat,double Lon);
public sealed record FreePort(string Id,string Name,double Lat,double Lon,string Specialty);
public sealed record FreeLane(string From,string To,FreePoint[] Points);
public sealed record FreeShip(string Id,string Name,string Port,string Destination,double Lat,double Lon,double HeadingDegrees,bool Player);
public sealed record FreeStatus(int Day,string Date,string Season,string Wind,string Port,string Destination,int Remaining,long Cash,int Cargo,int Capacity,int Supplies);
public sealed record FreeMarketRow(string Id,string Name,int Stock,int Held,int AskCents,int BidCents);
public sealed record FreeQuote(string Port,string PortName,string Good,string GoodName,int Day,string Source,int BidCents);
public sealed record FreeEvent(string Kind,string Message,int Day);
public sealed record FreeVisit(string Port,string Name,int Day);

/// <summary>The player and the autonomous ships use the same economy, route network and day clock.</summary>
public sealed class FreeVoyage
{
    public const int DefaultSeed=1628;
    const string Player="player";
    private readonly World world;
    private readonly Catalog catalog;
    private readonly MerchantFleet fleet;
    private readonly Dictionary<string,FreePort> ports;
    private readonly Dictionary<string,string> shipNames;
    private readonly Dictionary<(string,string),RouteGeometry> geometry=new();
    private readonly List<FreeVisit> visits=new();

    public FreeVoyage(string json,int seed=DefaultSeed)
    {
        catalog=Catalog.Parse(json);
        world=new World(catalog,seed);
        fleet=new MerchantFleet(catalog.Ports.Select(p=>p.Id),world.Actors,seed);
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
        for(int i=0;i<8;i++) AdvanceWorld();
        visits.Add(new("yuegang",PortName("yuegang"),world.Day));
        LastEvent=new("welcome","從月港啟航。先看貨價與補給，選一個你想去的港。",world.Day);
    }

    public IReadOnlyList<FreePort> Ports { get; }
    public IReadOnlyList<FreeLane> Lanes { get; }
    public IReadOnlyList<FreeVisit> Visits=>visits.AsReadOnly();
    public FreeEvent? LastEvent { get; private set; }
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
            int year=catalog.StartYear+world.Day/365;
            var day=new DateOnly(year,1,1).AddDays(world.Day%365+(DateTime.IsLeapYear(year)&&world.Day%365>=59?1:0));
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

    public Outcome Buy(string good,int n)=>Trade(good,n,true);
    public Outcome Sell(string good,int n)=>Trade(good,n,false);
    private Outcome Trade(string good,int n,bool buy)
    {
        string action=buy?"買進":"賣出";
        var result=world.Apply(new(Player,buy?"buy":"sell",good,n));
        Note(result.Ok?"trade":"blocked",result.Ok
            ?$"{action}{CargoName(good)} {result.Units} 件；{(buy?"支出":"實收")} {Money(result.Cents)}。"
            :$"未能{action}{CargoName(good)}：{Explain(result.Reason)}。");
        return result;
    }

    public Outcome Refill(int n)
    {
        var result=world.Apply(new(Player,"refill","",n));
        Note(result.Ok?"refill":"blocked",result.Ok
            ?$"補給裝船，增加 {result.Units} 天；扣款 {Money(result.Cents)}。"
            :$"無法補給：{Explain(result.Reason)}。");
        return result;
    }

    public Outcome SetCourse(string port)
    {
        bool atSea=world.Observe(Player).Port=="";
        var result=world.Apply(new(Player,atSea?"reroute":"sail",port));
        Note(result.Ok?(atSea?"turn":"departure"):"blocked",result.Ok
            ?$"{(atSea?"改道前往":"離港前往")}{PortName(port)}，尚需 {result.Units} 天。"
            :$"無法啟航：{Explain(result.Reason)}。");
        // A turn back made exactly at the harbor mouth can legally finish without a day passing.
        if(result.Ok&&atSea&&world.Observe(Player).Port is { Length:>0 })
            RecordArrival(port);
        return result;
    }

    public void Tick()
    {
        var before=world.Observe(Player);
        var count=world.Meetings.Count;
        AdvanceWorld();
        var after=world.Observe(Player);
        LastEvent=null;
        if(before.Port==""&&after.Port!="")
        {
            RecordArrival(after.Port);
            return;
        }
        var contact=world.Meetings.Skip(count).FirstOrDefault(x=>x.First==Player||x.Second==Player);
        if(contact==null)return;
        var partner=contact.First==Player?contact.Second:contact.First;
        var added=after.Known.Values.Where(q=>!before.Known.TryGetValue(q.Port,out var prior)||q.Day>prior.Day)
            .OrderByDescending(q=>q.Day).FirstOrDefault();
        LastEvent=new("encounter",added==null
            ?$"海上遇見{Name(partner)}，這次沒有更新的報價。"
            :$"海上遇見{Name(partner)}；收到{PortName(added.Port)}第 {added.Day} 日的報價。看看是否值得改道。",
            world.Day);
    }

    private void AdvanceWorld()
    {
        fleet.Act(world);
        if(!world.Apply(new(Player,"tick")).Ok)throw new InvalidOperationException("時間沒有前進。");
    }

    private void RecordArrival(string port)
    {
        bool newPort=visits.All(v=>v.Port!=port);
        visits.Add(new(port,PortName(port),world.Day));
        LastEvent=new("arrival",newPort
            ?$"第一次靠泊{PortName(port)}。在地貨：{ports[port].Specialty}，可讀已送達的商情。"
            :$"抵達{PortName(port)}。可交易、整補，或找下一條商路。",world.Day);
    }

    private void Note(string kind,string text)=>LastEvent=new(kind,text,world.Day);

    private static string Explain(string reason)=>reason switch {
        "at-sea"=>"海上不能操作港口櫃檯", "quantity"=>"件數至少為一", "stock"=>"港口存貨不足，其他商船也在買",
        "quota"=>"這個五日交易窗的基本額度已用完", "capacity"=>"貨艙空位不夠", "cash"=>"現金不足",
        "cargo"=>"船上沒有足夠貨物", "supplies"=>"存糧撐不到那個港", "supplies-limit"=>"船上最多裝 120 天補給",
        "route"=>"已在這個港或走同一條航線", "port"=>"找不到港口", _=>reason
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
