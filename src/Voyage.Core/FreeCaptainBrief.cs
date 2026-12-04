namespace Voyage.Core;

public sealed record FreeCaptainBrief(string Activity,string Port,string Heading,string Detail,
    string Good="",int Quantity=0,bool CanPreviewMarket=false);

public sealed partial class FreeVoyage
{
    /// <summary>Only carried papers, local counters and the player's own log are visible here.</summary>
    public FreeCaptainBrief[] CaptainBrief()
    {
        var status=Status;
        var cards=new List<FreeCaptainBrief>(2);
        if(ManilaDispatch is {Stage:"active",Lead:{} race})
        {
            int eta=DaysTo(race.Port);
            cards.Add(new("manila-packet",race.Port,"一封得先到的河口快信",
                $"去{race.PortName}，最遲 {race.DueDate}，也不能晚過{race.Name}。這裡估 {eta} 日。"));
        }
        var courier=CourierLetter;
        if(courier is {Phase:"sealed",DueDate:{} due})
            cards.Add(new("message",courier.RecipientPort,"有一封信", $"交給{PortName(courier.RecipientPort)}的林淺；{due}（含當天）。"));
        else if(courier is {Phase:"delivered"})
            cards.Add(new("reply","yuegang","口信可以捎回去","回月港時交給沈照汐；沒有期限，照自己的生意走。"));

        if(cards.Count<2&&LinHasInvitation)
            cards.Add(new("invite-lin","tayouan","問林淺願不願意上船","她在大員港邊酒館。想帶個會看報齡的人，順路問她；不會替你決定。"));

        if(cards.Count==0&&NorthChartProgress=="carried")
            cards.Add(new("chart","yuegang","潮冊在船上","月港望潮酒館的沈照汐想看看這兩筆岸影。無期限。"));
        if(cards.Count==0&&RiverLedger is {Phase:"active"} river)
        {
            int need=RiverLot-river.Sold-river.Loaded;
            cards.Add(need>0?new("river-load","hoian","茶肆等一張真帳",$"在會安還要裝 {need} 件{river.GoodName}。",
                        river.Good,need,status.Port=="hoian"):
                new("river-sale",river.Port,"船上有約好的貨",$"在{river.PortName}照市價賣出{river.GoodName}。沒有期限。"));
        }

        var offer=Offers().Where(o=>o.DaysLeft>=0&&o.DaysLeft>=o.EtaDays&&
                (o.CanDeliver||o.Held>=o.Units&&o.EtaDays<=status.Supplies))
            .OrderByDescending(o=>o.CanDeliver).FirstOrDefault();
        if(offer!=null&&cards.Count<2)
            cards.Add(new("paper",offer.Port,$"{offer.BuyerName}收{offer.GoodName}",
                $"{offer.Units} 件在船上，{offer.DueDate} 前交到{offer.PortName}。船單整批 {Money(offer.TotalCents)}。"));

        if(cards.Count<2&&RigJobReady&&fittedRig=="")
            cards.Add(new("rig","yuegang","換一個真正用得上的船裝",
                $"帶 {Money(RefitCostCents)} 銀到月港造船棚。擴 {RefitExtraHold} 艙，或每趟多一次借風，任選一項。"));
        int stored=macauDepot.Values.Sum();
        if(cards.Count<2&&stored>0)
            cards.Add(new("macau-depot","macau","寄棧裡還有你的貨",
                $"澳門藍花寄棧暫放 {stored} 件。沒有期限；哪天順路、艙有空，再親自領。"));
        if(cards.Count<2&&BestCarriedLead(status,cards.Select(c=>c.Port).ToHashSet(StringComparer.Ordinal)) is {} trade)
            cards.Add(trade);
        if(cards.Count<2&&MissingPort(status,cards.Select(c=>c.Port).ToHashSet(StringComparer.Ordinal)) is {} explore)
            cards.Add(explore);
        return cards.ToArray();
    }

    private FreeCaptainBrief? BestCarriedLead(FreeStatus status,HashSet<string> exclude)
    {
        int day=status.Day;
        var holdings=Manifest().ToDictionary(c=>c.Id,c=>c.Held,StringComparer.Ordinal);
        var sources=Reports().Where(x=>!exclude.Contains(x.Port)).ToArray();
        if(sources.Length==0)return null;
        var localCost=new Dictionary<string,long?>(StringComparer.Ordinal);
        var distance=new Dictionary<string,int>(StringComparer.Ordinal);
        var best=sources.Select(quote=>
        {
            if(!distance.TryGetValue(quote.Port,out int eta))distance[quote.Port]=eta=DaysTo(quote.Port);
            int age=day-quote.Day+eta;
            if(eta<1||eta>110||age>38||AtSea&&eta>status.Supplies)return ((FreeCaptainBrief?)null,0L,0,0);
            int held=holdings[quote.Good],count=Math.Min(held,3);
            if(held==0)
            {
                if(AtSea)return ((FreeCaptainBrief?)null,0L,0,0);
                if(!localCost.TryGetValue(quote.Good,out long? projected))
                    localCost[quote.Good]=projected=TradePreview(quote.Good,3).BuyCents;
                if(!projected.HasValue)return ((FreeCaptainBrief?)null,0L,0,0);
                count=3;
            }
            long price=(long)quote.BidCents*count;
            long cost=held>0?0:localCost[quote.Good]!.Value;
            long food=(long)eta*World.SupplyCents;
            if(price<=cost+food||(long)Math.Max(0,eta-status.Supplies)*World.SupplyCents+cost>status.Cash)
                return ((FreeCaptainBrief?)null,0L,0,0);
            var item=new FreeCaptainBrief("trade",quote.Port,$"{quote.GoodName}往{quote.PortName}",
                $"{OfferDate(quote.Day)}／{quote.Source}；到港時報約舊 {age} 日。\n"+(held>0?
                    $"船上 {count} 件，扣航糧後估回 {Money(price-food)} 銀；未扣舊貨款。":
                    $"三件買 {Money(cost)}，照舊報扣航糧淨估 {Money(price-cost-food)} 銀。不是現價。"),
                quote.Good,count,held==0);
            return (item,price-cost-food,age,eta);
        }).Where(x=>x.Item1!=null).OrderByDescending(x=>x.Item2).ThenBy(x=>x.Item3).ThenBy(x=>x.Item4)
            .ThenBy(x=>x.Item1!.Port,StringComparer.Ordinal).ThenBy(x=>x.Item1!.Good,StringComparer.Ordinal).FirstOrDefault();
        return best.Item1;
    }

    private FreeCaptainBrief? MissingPort(FreeStatus status,HashSet<string> exclude)
    {
        var candidate=Ports.Where(p=>!exclude.Contains(p.Id)&&p.Id!=status.Port&&!visits.Any(v=>v.Port==p.Id))
            .Select(p=>(p.Id,p.Name,Eta:DaysTo(p.Id))).Where(x=>x.Eta>0&&(!AtSea||x.Eta<=status.Supplies))
            .OrderBy(x=>x.Eta).ThenBy(x=>x.Id,StringComparer.Ordinal).FirstOrDefault();
        return candidate.Id==null?null:new("explore",candidate.Id,$"去沒靠過的{candidate.Name}",
            $"此刻估 {candidate.Eta} 日。到港才知道在地貨的實際庫存和價格。");
    }
}
