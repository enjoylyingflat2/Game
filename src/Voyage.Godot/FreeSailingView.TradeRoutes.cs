using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private VBoxContainer tradingRoutes=null!;
    private Label tradingRouteEmpty=null!;
    private Button tradingRouteButton=null!;
    private readonly VBoxContainer[] tradingRouteCards=new VBoxContainer[2];
    private readonly Label[] tradingRouteLabels=new Label[2];
    private readonly Button[] tradingRouteActions=new Button[2];
    private FreeTradeRoute[] currentTradingRoutes=[];

    void AddTradeRouteButton(HBoxContainer footer)
        =>tradingRouteButton=Act(footer,"TradeRoutesButton","跑商選擇",()=>Page("trade-routes"));

    void AddTradeRoutes()
    {
        tradingRoutes=Col(rail);
        Line(tradingRoutes,"出港前，想走哪一條？",20,Gold);
        Line(tradingRoutes,"比較扣航糧的差額。舊報不是現價，帶貨時以本港賣價為基準。",13,Muted);
        tradingRouteEmpty=Line(tradingRoutes,"現有報價不足以判斷獲利。可先查本港貨，再決定要不要探新港；不必在碼頭等。",15,Muted);
        for(int i=0;i<tradingRouteCards.Length;i++)
        {
            int n=i;
            var paper=new PanelContainer();
            paper.AddThemeStyleboxOverride("panel",Box(new("#f8ecd0"),new("#b3a17b"),9,8));
            tradingRoutes.AddChild(paper);
            var col=tradingRouteCards[i]=Col(paper);
            tradingRouteLabels[i]=Line(col,"",15,Ink);
            tradingRouteActions[i]=Act(col,"TradeRoute"+i,"查本港貨",()=>ReadTradeRoute(n));
        }
        Act(tradingRoutes,"TradeRoutesMarket","看本港現價",()=>Page("market"));
        Act(tradingRoutes,"TradeRoutesChart","回海圖選港",ReturnChart);
        tradingRoutes.Hide();
    }

    void RefreshTradeRoutes(bool dock)
    {
        tradingRouteButton.Visible=dock;
        tradingRoutes.Visible=tab=="trade-routes"&&dock;
        if(!tradingRoutes.Visible)return;
        currentTradingRoutes=Game.TradeRoutes();
        SetMeta("trade_route_count",currentTradingRoutes.Length);
        tradingRouteEmpty.Visible=currentTradingRoutes.Length==0;
        for(int i=0;i<tradingRouteCards.Length;i++)
        {
            ((Control)tradingRouteCards[i].GetParent()).Visible=i<currentTradingRoutes.Length;
            if(i>=currentTradingRoutes.Length)continue;
            var r=currentTradingRoutes[i];
            tradingRouteLabels[i].Text=$"{r.PortName}／{r.GoodName} {r.Units} 件，{r.Eta} 日\n"+
                (r.ReportAge is int age?$"依舊報估 +{Money(r.NetCents)}，到港報齡 {age} 日":
                    $"照船單差額 +{Money(r.NetCents)}，仍須真的遇到買家")+
                (r.BuyCents is long cost?$"\n本港補貨 {Money(cost)}":"")+
                $"\n{r.Source}";
            tradingRouteActions[i].Text=r.BuyCents.HasValue?"標記港口／查看要買的貨":
                r.BuyerId.Length>0?"查看船單":"標記港口";
        }
    }

    void ReadTradeRoute(int i)
    {
        if(Game.AtSea||i>=currentTradingRoutes.Length)return;
        var r=currentTradingRoutes[i];
        if(r.Port!=Game.Status.Port)Select(r.Port);
        if(r.BuyCents.HasValue)
        {
            good=r.Good;
            quantity.Value=Math.Max(1,r.Units-Game.Manifest().First(x=>x.Id==r.Good).Held);
            Page("market");DeskTop();
        }
        else if(r.BuyerId.Length>0&&Game.SelectOffer(r.BuyerId)){Page("offers");DeskTop();}
    }
}
