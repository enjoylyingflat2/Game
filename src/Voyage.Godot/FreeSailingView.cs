using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView : Control
{
    public FreeVoyage Game=null!;
    public Action Leave=null!;
    static readonly Color Ivory=new("#f8edcf"), Muted=new("#becfc3"), Gold=new("#f5c77d"), Ink=new("#163541");
    VBoxContainer body=null!, rail=null!, harbor=null!, market=null!, reports=null!;
    Label clock=null!, account=null!, notice=null!, course=null!, prices=null!, tradeHint=null!,receipts=null!, wind=null!, intel=null!,log=null!;
    VBoxContainer offers=null!;
    Label offerCard=null!,offerReceipt=null!;
    Button offerMarket=null!,offerPort=null!,offerDeliver=null!;
    Button goods=null!,reportGoods=null!,marketTab=null!,reportsTab=null!;
    CargoPickerOverlay picker=null!;
    SpinBox quantity=null!;
    Button qtyPlus=null!,qtyMinus=null!,qtyMin=null!,buyMax=null!,sellMax=null!;
    string reportGood="silk";
    SeaAtlas chart=null!;
    Button sail=null!,pause=null!,speedButton=null!,wait=null!,supply=null!,buy=null!,sell=null!;
    string port="",good="silk",tab="harbor",eventKind="";
    QuaySilhouette quayArt=null!;
    int speed=1; bool paused=true;
    double phase,frame; FreeShip[] ships=[];
    static Label Line(Container parent,string text,int size,Color color,bool wrap=true)
    {
        var l=new Label{Text=text,MouseFilter=MouseFilterEnum.Ignore};
        if(wrap)l.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",color);parent.AddChild(l);return l;
    }
    static Button Act(Container parent,string id,string text,Action run)
    {
        var b=new Button{Name=id,Text=text,MouseDefaultCursorShape=CursorShape.PointingHand};
        b.AddThemeFontSizeOverride("font_size",16);b.Pressed+=run;parent.AddChild(b);return b;
    }
    static HBoxContainer Row(Container p){var r=new HBoxContainer();r.AddThemeConstantOverride("separation",8);p.AddChild(r);return r;}
    static VBoxContainer Col(Container p){var c=new VBoxContainer();c.AddThemeConstantOverride("separation",8);p.AddChild(c);return c;}
    static string Money(long cents)=>(cents/100m).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
    public override void _Ready()
    {
        var bg=new ColorRect{Color=Ink,MouseFilter=MouseFilterEnum.Ignore};AddChild(bg);bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach(var side in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+side,14);
        body=Col(margin);
        var top=Row(body);Line(top,"月 港 信 局   ／   海 圖",22,Gold,false);
        clock=Line(top,"",18,Ivory,false);clock.SizeFlagsHorizontal=SizeFlags.ExpandFill;clock.HorizontalAlignment=HorizontalAlignment.Center;
        pause=Act(top,"PauseButton","",()=>{if(Game.Status.Port==""){paused=!paused;Refresh();}});
        speedButton=Act(top,"SpeedButton","",()=>{speed=speed==1?3:speed==3?8:1;Refresh();});
        Act(top,"ReturnTitle","回標題",()=>Leave());
        var middle=Row(body);middle.SizeFlagsVertical=SizeFlags.ExpandFill;
        chart=new SeaAtlas{Game=Game,SelectPort=Select,SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ExpandFill};
        middle.AddChild(chart);
        var scroll=new ScrollContainer{CustomMinimumSize=new Vector2(350,0),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};middle.AddChild(scroll);
        rail=Col(scroll);rail.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        quayArt=new QuaySilhouette{CustomMinimumSize=new Vector2(0,80),MouseFilter=MouseFilterEnum.Ignore};rail.AddChild(quayArt);
        account=Line(rail,"",17,Ivory);wind=Line(rail,"",15,Muted);
        var nav=Row(rail);Act(nav,"HarborTab","航簿",()=>Page("harbor"));
        marketTab=Act(nav,"MarketTab","交易所",()=>Page("market"));
        reportsTab=Act(nav,"ReportsTab","船傳商情 [R]",()=>Page("reports"));
        Act(nav,"OffersTab","船單 [O]",()=>Page("offers"));
        harbor=Col(rail);course=Line(harbor,"",20,Gold);sail=Act(harbor,"SailButton","定航向",SetCourse);
        var quay=Row(harbor);supply=Act(quay,"SupplyFive","補給五日",()=>Command(()=>Game.Refill(5)));wait=Act(quay,"WaitDay","等一天",WaitDay);
        log=Line(harbor,"",15,Muted);
        market=Col(rail);Line(market,"本港現貨  ／  按件交易",19,Gold);
        goods=Act(market,"GoodSelector","",()=>OpenPicker(false));
        goods.Alignment=HorizontalAlignment.Left;
        prices=Line(market,"",16,Ivory);
        var q=Row(market);Line(q,"件數",15,Muted,false);
        qtyMinus=Act(q,"QtyMinus","−",()=>quantity.Value--);
        quantity=new SpinBox{Name="TradeQuantity",MinValue=1,MaxValue=Game.Status.Capacity,Step=1,Value=1,CustomMinimumSize=new Vector2(85,0)};
        q.AddChild(quantity);quantity.GetLineEdit().ContextMenuEnabled=false;
        quantity.ValueChanged+=_=>Refresh();
        qtyPlus=Act(q,"QtyPlus","＋",()=>quantity.Value++);
        var tr=Row(market);buy=Act(tr,"BuyOne","買進 [B]",()=>Trade(true));sell=Act(tr,"SellOne","賣出 [S]",()=>Trade(false));
        var quick=Row(market);
        qtyMin=Act(quick,"QtyMin","一件",()=>quantity.Value=1);
        buyMax=Act(quick,"BuyMax","帶入買上限",()=>FillMaximum(true));
        sellMax=Act(quick,"SellMax","帶入全賣量",()=>FillMaximum(false));
        tradeHint=Line(market,"",14,Gold);
        tradeHint.CustomMinimumSize=new Vector2(0,19);tradeHint.Name="TradeHint";
        receipts=Line(market,"",14,Muted);
        reports=Col(rail);Line(reports,"已送達的行情",20,Gold);
        reportGoods=Act(reports,"ReportGoodSelector","",()=>OpenPicker(true));
        reportGoods.Alignment=HorizontalAlignment.Left;
        intel=Line(reports,"",15,Ivory);intel.Name="ReportCards";
        offers=Col(rail);Line(offers,"商船收貨單",20,Gold);
        offerCard=Line(offers,"",16,Ivory);offerCard.Name="OfferCard";
        var links=Row(offers);
        offerMarket=Act(links,"OfferMarket","查本港貨",()=>{
            if(Game.AtSea||Game.Offer is not {} order||order.DaysLeft<0)return;
            good=order.Good;quantity.Value=order.Units;Page("market");
        });
        offerPort=Act(links,"OfferPort","在海圖標交貨港",()=>{
            if(Game.Offer is {} order&&order.DaysLeft>=0)Select(order.Port);
        });
        offerDeliver=Act(offers,"OfferDeliver","交貨收銀",()=>Command(Game.DeliverOffer));
        offerReceipt=Line(offers,"",14,Gold);
        notice=Line(body,"",17,Gold);notice.Text="月港開市。先在交易所挑貨，再點海圖上的港名定航。";
        picker=new CargoPickerOverlay{Name="CargoPickerOverlay"};AddChild(picker);
        port=Game.Status.Port;SetMeta("mode","free");ShowEvent();Refresh();GD.Print("VOYAGE_FREE_READY");
    }
    void Page(string p){picker.Close();tab=p;Refresh();}
    void OpenPicker(bool intelligence)
    {
        if(!intelligence&&Game.AtSea)return;
        var choices=intelligence?Game.Manifest():Game.Market().Select(row=>new FreeCargoChoice(row.Id,row.Name,row.Held)).ToArray();
        picker.Open(intelligence?reportGoods:goods,choices,intelligence?reportGood:good,intelligence,id=>{
            if(intelligence)reportGood=id;else good=id;
            Refresh();
        });
    }
    void Select(string id){port=id;Page("harbor");}
    void FillMaximum(bool buying)
    {
        var limits=Game.TradePreview(good,(int)quantity.Value);
        int available=buying?limits.MaxBuy:limits.MaxSell;
        if(available>0)quantity.Value=available;
    }
    void Trade(bool buying)
    {
        if(Game.AtSea)return;
        int n=(int)quantity.Value;
        var receipt=buying?Game.Buy(good,n):Game.Sell(good,n);
        ShowEvent();
        if(!receipt.Ok)
        {
            var allowed=Game.TradePreview(good,n);
            int max=buying?allowed.MaxBuy:allowed.MaxSell;
            if(max>0&&n>max)notice.Text=$"這筆選了 {n} 件，本次最多能{(buying?"買":"賣")} {max} 件。";
        }
        Refresh();
    }
    void Command(Func<Outcome> operation){operation();ShowEvent();Refresh();}
    void ShowEvent(){if(Game.LastEvent is {} e){eventKind=e.Kind;notice.Text=e.Message;if(e.Kind is "arrival" or "encounter"){paused=true;if(e.Kind=="arrival"){picker.Close();port=Game.Status.Port;tab="harbor";}else tab="reports";}}}
    void SetCourse(){if(!sail.Disabled){var r=Game.SetCourse(port);if(r.Ok){phase=0;paused=false;}ShowEvent();Refresh();}}
    void WaitDay(){if(Game.Status.Port!=""){Game.Tick();notice.Text="潮水換了一輪。";ShowEvent();Refresh();}}
    public override void _Process(double delta)
    {
        if(paused||!Game.AtSea)return;
        phase+=delta*speed/1.6;
        while(phase>=1&&!paused){phase-=1;Game.Tick();ShowEvent();if(paused)phase=0;Refresh();}
        frame+=delta;if(frame>=.07){frame=0;UpdateShips();}
    }
    void UpdateShips(){ships=Game.Ships(phase);chart.Ships=ships;chart.Course=Game.ActiveCourse(phase);chart.QueueRedraw();}
    void Refresh()
    {
        var s=Game.Status;bool dock=s.Port.Length>0;
        harbor.Visible=tab=="harbor";market.Visible=tab=="market";reports.Visible=tab=="reports";offers.Visible=tab=="offers";
        RefreshOffer(dock);
        chart.Selected=port;UpdateShips();clock.Text=s.Date+"   "+s.Season;
        pause.Disabled=dock;pause.Text=paused?"續航 [空白]":"暫停 [空白]";speedButton.Text=$"時間 ×{speed} [F]";quayArt.Port=s.Port;quayArt.QueueRedraw();
        var player=ships.First(x=>x.Player);
        account.Text=(dock?"泊於 "+Game.PortName(s.Port):"航向 "+Game.PortName(s.Destination)+$"　餘 {s.Remaining} 天")+
            $"\n船銀 {Money(s.Cash)}　貨 {s.Cargo}/{s.Capacity}　糧 {s.Supplies} 日";
        wind.Text=s.Wind+(dock?"":"　／　艏向 "+Math.Round(player.HeadingDegrees)+"°");
        var place=Game.Ports.First(p=>p.Id==port);bool same=dock&&s.Port==port;
        int eta=same?0:Game.DaysTo(port);
        course.Text=place.Name+(same?"　／　停泊中":$"　／　約 {eta} 天")+"\n市舶特產："+place.Specialty+(same?"":s.Supplies>=eta?$"\n抵達預估餘糧 {s.Supplies-eta} 天":$"\n警示：船糧短缺 {eta-s.Supplies} 天");
        sail.Text=dock?"起錨前往 "+place.Name:"改航 "+place.Name;sail.Disabled=same||(!dock&&s.Destination==port);
        wait.Disabled=supply.Disabled=!dock;
        var visited=Game.Visits.Select(v=>v.Port).Distinct().ToHashSet();
        var next=Game.Ports.Where(p=>!visited.Contains(p.Id)).OrderBy(p=>Game.DaysTo(p.Id)).FirstOrDefault();
        log.Text=$"船長航簿 · 已到訪 {visited.Count}/{Game.Ports.Count} 港\n"+
            string.Join("　",Game.Visits.TakeLast(5).Select(v=>$"{v.Name}・{v.Day}日"))+
            (next==null?"\n六港皆到過，換一批貨再試一趟，也可以繼續自由航行。":$"\n可選目標：到尚未靠過的{next.Name}看看。")+
            "\n\n海圖上選港可改航。遇船或抵港會自動停下。";
        var item=Game.Market().FirstOrDefault(x=>x.Id==good);
        var manifest=Game.Manifest();
        var trading=manifest.First(x=>x.Id==good);
        var reading=manifest.First(x=>x.Id==reportGood);
        goods.Text=$"{trading.Name}  ▾";
        reportGoods.Text=$"{reading.Name} · 船上 {reading.Held}  ▾";
        int n=(int)quantity.Value;var preview=Game.TradePreview(good,n);
        goods.Disabled=!dock;quantity.Editable=dock;
        qtyMin.Disabled=qtyMinus.Disabled=!dock||n<=1;
        qtyPlus.Disabled=!dock||n>=Math.Max(1,Math.Max(preview.MaxBuy,preview.MaxSell));
        buy.Disabled=!dock||preview.BuyCents==null;sell.Disabled=!dock||preview.SellCents==null;
        buyMax.Disabled=!dock||preview.MaxBuy<=0;sellMax.Disabled=!dock||preview.MaxSell<=0;
        prices.Text=item==null?"海上無交易所，靠港後開市。":
            $"單件買 {Money(item.AskCents)}　賣 {Money(item.BidCents)}\n庫存 {item.Stock}　船上 {item.Held}　可買 {preview.MaxBuy}／可賣 {preview.MaxSell}"+
            $"\n{n} 件總額：買 {(preview.BuyCents is long bc?Money(bc):"—")}／賣 {(preview.SellCents is long sc?Money(sc):"—")}";
        tradeHint.Text=(!dock||preview.BuyCents!=null)?"":preview.MaxBuy>0?$"這筆 {n} 件，剩餘可買 {preview.MaxBuy} 件。":
            EmptyBuyHint(Game.TradePreview(good,1).BuyBlock);
        receipts.Text="碼頭近帳\n"+string.Join("\n",Game.HarborReceipts());
        var comparison=Game.CompareReports(reportGood,port);
        var focus=comparison.FirstOrDefault(x=>x.Focused);
        intel.Text="舊報並非保價。出海後仍可換貨物查閱。\n\n"+string.Join("\n\n",comparison.Select(q=>
            $"{(q.Focused?"◆ ":"")}{q.PortName}　約 {q.DaysToPort} 天"+
            (q.BidCents is int bid?$"　收 {Money(bid)}\n{q.Date} ・ {q.Source}\n報齡 {q.AgeNow} 天 → 到港約 {q.AgeAtArrival} 天":"\n未知：尚無已送達的報價")));
        var anchor=Game.Ships(0).First(x=>x.Player);SetMeta("player_lat",anchor.Lat);SetMeta("player_lon",anchor.Lon);
        SetMeta("report_count",Game.Reports().Length);SetMeta("moving_ships",ships.Count(x=>x.Port==""));
        SetMeta("trade_qty",n);SetMeta("buy_max",preview.MaxBuy);SetMeta("sell_max",preview.MaxSell);
        SetMeta("buy_preview_cents",preview.BuyCents??-1);SetMeta("sell_preview_cents",preview.SellCents??-1);
        SetMeta("report_good",reportGood);SetMeta("report_focus",focus?.Port??"");
        SetMeta("report_focus_known",focus?.BidCents!=null);SetMeta("report_focus_eta",focus?.DaysToPort??-1);
        SetMeta("report_focus_age_at_arrival",focus?.AgeAtArrival??-1);
        SetMeta("port",s.Port);SetMeta("destination",s.Destination);SetMeta("day",s.Day);SetMeta("cargo",s.Cargo);SetMeta("cash_cents",s.Cash);SetMeta("supplies",s.Supplies);SetMeta("paused",paused);SetMeta("speed",speed);SetMeta("selected_port",port);SetMeta("event_kind",eventKind);SetMeta("ship_count",ships.Length);
        ExportInputTrace.Hits(this,marketTab,reportsTab,goods,reportGoods);
    }
    static string EmptyBuyHint(string cause)=>cause.Contains("交易窗",StringComparison.Ordinal)
        ?"本窗買入額度已用完。":"目前不能買："+cause+"。";
    void RefreshOffer(bool dock)
    {
        var o=Game.Offer;bool active=o!=null&&o.DaysLeft>=0&&o.State!="expired";
        offerMarket.Disabled=!active||!dock;offerPort.Disabled=!active;
        offerDeliver.Disabled=o?.CanDeliver!=true;
        offerReceipt.Text=Game.LastOfferResult??"";
        offerReceipt.Visible=offerReceipt.Text.Length>0;
        if(o==null)offerCard.Text="暫無新船單。靠港或遇船時可留意新消息。";
        else
        {
            string state=o.State switch
            {
                "ready"=>"可整批交貨",
                "expired"=>"已逾期",
                "waiting" when o.Held<o.Units=>$"還缺 {o.Units-o.Held} 件",
                "waiting"=>"等待買主到港",
                "voyage" when o.EtaDays>o.DaysLeft=>"照目前航日，趕不上收貨期限",
                _=>"請靠泊交貨港"
            };
            offerCard.Text=$"{o.BuyerName}　刊登 {o.PostedDate}\n{ o.PortName }　{(o.EtaDays==0?"已在交貨港":$"約 {o.EtaDays} 天")}" +
                $"\n{o.GoodName} × {o.Units}　整批 {Money(o.TotalCents)}（船上 {o.Held} 件）" +
                $"\n期限 {o.DueDate}（含當日）　{(active?$"剩 {o.DaysLeft} 天":state)}"+
                (active?$"\n{state}":"") +
                (o.LocalMarketCents is long lot?$"\n本港同量市價 {Money(lot)}":"");
        }
        SetMeta("offer_good",o?.Good??"");SetMeta("offer_port",o?.Port??"");
        SetMeta("offer_due_in",o?.DaysLeft??-1);SetMeta("offer_total_cents",o?.TotalCents??0);
        SetMeta("offer_can_deliver",o?.CanDeliver??false);SetMeta("offer_result",Game.LastOfferResult??"");
    }
    public override void _Input(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true,Echo:false} k)return;
        if(picker.Visible)
        {
            if(k.Keycode==Key.Escape){picker.Close();GetViewport().SetInputAsHandled();}
            return;
        }
        if(GetViewport().GuiGetFocusOwner() is LineEdit)return;
        switch(k.Keycode){case Key.Space:if(Game.Status.Port==""){paused=!paused;Refresh();}break;
        case Key.F:speed=speed==1?3:speed==3?8:1;Refresh();break;
        case Key.B:Trade(true);break;case Key.S:Trade(false);break;case Key.R:Page("reports");break;case Key.O:Page("offers");break;default:return;}
        GetViewport().SetInputAsHandled();
    }
}
