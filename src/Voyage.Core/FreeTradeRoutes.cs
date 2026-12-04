namespace Voyage.Core;

public sealed record FreeTradeRoute(string Port,string PortName,string Good,string GoodName,
    int Units,int Eta,int? ReportAge,long NetCents,string Source,string BuyerId,long? BuyCents);

public sealed partial class FreeVoyage
{
    /// <summary>Compare feasible routes using only papers already delivered to this ship.</summary>
    public FreeTradeRoute[] TradeRoutes()
    {
        var status=Status;
        if(status.Port=="")return [];
        var choices=new List<FreeTradeRoute>();
        var held=Manifest().ToDictionary(x=>x.Id,x=>x.Held,StringComparer.Ordinal);
        var distances=new Dictionary<string,int>(StringComparer.Ordinal);
        int Eta(string port)=>distances.TryGetValue(port,out int n)?n:distances[port]=DaysTo(port);
        foreach(var offer in Offers())
        {
            if(offer.DaysLeft<0||offer.EtaDays>offer.DaysLeft)continue;
            int need=Math.Max(0,offer.Units-offer.Held);
            var buy=need==0?null:TradePreview(offer.Good,need).BuyCents;
            var local=offer.Held>0?TradePreview(offer.Good,Math.Min(offer.Held,offer.Units)).SellCents:null;
            if(need>0&&!buy.HasValue||offer.Held>0&&!local.HasValue)continue;
            long food=(long)offer.EtaDays*World.SupplyCents;
            long neededFood=(long)Math.Max(0,offer.EtaDays+3-status.Supplies)*World.SupplyCents;
            long cash=(buy??0)+neededFood;
            long delta=offer.TotalCents-(buy??0)-(local??0)-food;
            if(cash<=status.Cash&&delta>0)
                choices.Add(new(offer.Port,offer.PortName,offer.Good,offer.GoodName,offer.Units,offer.EtaDays,
                    null,delta,$"{offer.BuyerName}｜{offer.DueDate} 到期",offer.BuyerId,buy));
        }
        foreach(var q in Reports())
        {
            if(q.Port==status.Port)continue;
            int eta=Eta(q.Port);
            int age=status.Day-q.Day+eta;
            if(age>40||eta<=0)continue;
            int aboard=held[q.Good],units=aboard>0?Math.Min(aboard,3):3;
            var preview=TradePreview(q.Good,units);
            if(aboard>0&&!preview.SellCents.HasValue||aboard==0&&!preview.BuyCents.HasValue)continue;
            long? buy=aboard==0?preview.BuyCents:null;
            long value=(buy??preview.SellCents)!.Value;
            long net=(long)q.BidCents*units-value-(long)eta*World.SupplyCents;
            if(net<=0||(buy??0)+(long)Math.Max(0,eta+3-status.Supplies)*World.SupplyCents>status.Cash)continue;
            choices.Add(new(q.Port,PortName(q.Port),q.Good,CargoName(q.Good),units,eta,age,net,
                $"{q.Source} · {OfferDate(q.Day)}","",buy));
        }
        return choices.OrderByDescending(x=>x.NetCents)
            .ThenBy(x=>x.ReportAge??0).ThenBy(x=>x.Eta)
            .ThenBy(x=>x.Port,StringComparer.Ordinal).ThenBy(x=>x.Good,StringComparer.Ordinal)
            .GroupBy(x=>x.Port,StringComparer.Ordinal).Select(group=>group.First()).Take(2).ToArray();
    }
}
