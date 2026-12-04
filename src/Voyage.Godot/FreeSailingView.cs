using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView : Control
{
    public FreeVoyage Game=null!;
    public Action Leave=null!,ToggleFullscreen=null!;
    static readonly Color Paper=new("#f3e9d2"), Ivory=new("#213d34"), Muted=new("#496556"),
        Gold=new("#805037"), Ink=new("#233e35"), Cream=new("#fbefd6"), Pale=new("#d4e1d3");
    VBoxContainer body=null!, rail=null!, harbor=null!, market=null!, reports=null!, journal=null!;
    PanelContainer drawer=null!;
    ScrollContainer deskScroll=null!;
    Control chartPanel=null!;
    SeaNotice seaNotice=null!;
    VoyageFeel feedback=null!;
    FreeEncounterHint? recentCrossing;
    FreeEncounterChange? markedReport;
    int crossingDay,markedReportDay,ambientCrossings,decisionCrossings;
    bool lastCrossingDecision;
    Label freshReport=null!;
    Button reportMark=null!,refillRoute=null!;
    int refillNeed;
    Label clock=null!, account=null!, notice=null!, course=null!, prices=null!, tradeHint=null!,receipts=null!, intel=null!,log=null!,routeStatus=null!;
    Button details=null!,marketLedger=null!;
    bool detailsOpen,receiptsOpen;
    readonly List<FreeEvent> eventBook=new(8);
    readonly Dictionary<string,Button> tabButtons=new(StringComparer.Ordinal);
    VBoxContainer offers=null!,tavern=null!,pantry=null!;
    VBoxContainer tavernTalk=null!,tavernPeople=null!;
    Button tavernQuoteTab=null!,tavernPeopleTab=null!;
    Label noTavernStory=null!;
    bool intoTavernStory;
    YuegangHarborView landing=null!;
    Label portTitle=null!,tavernHeading=null!,tavernName=null!,tavernQuote=null!,pantryTitle=null!,pantryStock=null!;
    Label berthNote=null!;
    Button enterHarbor=null!,markTavernPort=null!,tavernSpecialty=null!,pantryBuy=null!,berthToggle=null!,berthNext=null!,berthMark=null!;
    bool lookInHold=true,berthOpen;
    int berthIndex;
    FreeRivalDeparture? viewedBerth;
    string advisedPort="";
    Label offerCard=null!,offerReceipt=null!,offerDispatch=null!;
    Button offerMarket=null!,offerPort=null!,offerDeliver=null!,offerNext=null!,offerArchive=null!;
    bool showExpiredPapers;
    Button goods=null!,reportGoods=null!,marketTab=null!,reportsTab=null!;
    CargoPickerOverlay picker=null!;
    SpinBox quantity=null!;
    Button qtyPlus=null!,qtyMinus=null!,qtyMin=null!,buyMax=null!,sellMax=null!;
    string reportGood="silk";
    SeaAtlas chart=null!;
    Button sail=null!,pause=null!,speedButton=null!,wait=null!,supply=null!,buy=null!,sell=null!;
    string port="",good="silk",tab="harbor",eventKind="";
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
        var button=StyleAction(id,text,run);
        parent.AddChild(button);
        return button;
    }
    static Button StyleAction(string id,string text,Action run)
    {
        var b=new Button{Name=id,Text=text,MouseDefaultCursorShape=CursorShape.PointingHand};
        b.AddThemeFontSizeOverride("font_size",16);
        b.AddThemeColorOverride("font_color",Ivory);
        b.AddThemeColorOverride("font_hover_color",Ivory);
        b.AddThemeColorOverride("font_pressed_color",Cream);
        b.AddThemeColorOverride("font_focus_color",Ivory);
        b.AddThemeColorOverride("font_disabled_color",new Color("#617366"));
        b.AddThemeStyleboxOverride("normal",Box(new("#e4d9bd"),new("#c3b28d"),9,5));
        b.AddThemeStyleboxOverride("hover",Box(new("#fff0ce"),new("#8e6d4d"),9,5));
        b.AddThemeStyleboxOverride("pressed",Box(Ink,new("#7b9681"),9,5));
        b.AddThemeStyleboxOverride("disabled",Box(new("#dfdbc8"),new("#d0cab2"),9,5));
        b.Pressed+=run;return b;
    }
    static StyleBoxFlat Box(Color fill,Color border,float h,float v)=>new(){
        BgColor=fill,BorderColor=border,BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,
        CornerRadiusTopLeft=5,CornerRadiusTopRight=5,CornerRadiusBottomLeft=5,CornerRadiusBottomRight=5,
        ContentMarginLeft=h,ContentMarginRight=h,ContentMarginTop=v,ContentMarginBottom=v
    };
    Button Tab(HBoxContainer nav,string key,string id,string text)
    {
        var b=Act(nav,id,text,()=>{if(key=="offers")OpenOffers();else Page(key);});
        b.SizeFlagsHorizontal=SizeFlags.ExpandFill;b.ToggleMode=true;tabButtons.Add(key,b);
        return b;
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
        var top=Row(body);
        portTitle=Line(top,"月港信局",21,Cream,false);
        clock=Line(top,"",15,Pale,false);
        account=Line(top,"",17,Cream,false);
        account.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        account.HorizontalAlignment=HorizontalAlignment.Center;
        pause=Act(top,"PauseButton","",ToggleSailing);
        speedButton=Act(top,"SpeedButton","",()=>{speed=speed==1?3:speed==3?8:1;Refresh();});
        AddDeckSwitch(top);
        enterHarbor=Act(top,"YuegangEnterHarbor","入月港 [H]",EnterHarbor);
        details=Act(top,"DetailsToggle","船務 [D]",ToggleDetails);
        Act(top,"FullscreenToggle","全畫面 [F11]",()=>ToggleFullscreen());
        var soundToggle=Act(top,"VoyageSoundToggle","音效",()=>{});
        Act(top,"ReturnTitle","回標題",ReturnTitle);
        var middle=new Control{Name="SeasonChartFrame",CustomMinimumSize=new Vector2(400,340),
            SizeFlagsVertical=SizeFlags.ExpandFill};body.AddChild(middle);
        chartPanel=new Control{Name="ChartPanel",MouseFilter=MouseFilterEnum.Ignore};
        middle.AddChild(chartPanel);chartPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        chart=new SeaAtlas{Name="SeaAtlas",Game=Game,SelectPort=Select,
            ShipInspected=id=>SetMeta("inspected_ship",id)};
        chartPanel.AddChild(chart);chart.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        chart.Resized+=()=>SetMeta("chart_width",chart.Size.X);
        SetMeta("inspected_ship","");
        landing=new YuegangHarborView{Name="YuegangHarbor",Market=()=>Page("market"),
            Tavern=()=>Page("tavern"),Supplies=()=>Page("supplies"),Chart=ReturnChart,
            BackToDock=()=>{detailsOpen=false;tab="harbor";Refresh();DeskTop();},Workshop=OpenWorkshop,Visible=false};
        chartPanel.AddChild(landing);landing.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddDeckStage(chartPanel);
        drawer=new PanelContainer{Name="DetailsDrawer",CustomMinimumSize=new Vector2(366,0)};
        const string ledgerPaper="res://Art/Ui/ledger-paper-b.webp";
        if(ResourceLoader.Exists(ledgerPaper)&&GD.Load<Texture2D>(ledgerPaper) is {} paneArt)
        {
            var matched=new StyleBoxTexture {
                Texture=paneArt,TextureMarginLeft=33,TextureMarginRight=33,
                TextureMarginTop=28,TextureMarginBottom=28,ContentMarginTop=17,
                ContentMarginBottom=14,ContentMarginLeft=15,ContentMarginRight=15
            };
            drawer.AddThemeStyleboxOverride("panel",matched);
            SetMeta("watercolor_drawer_loaded",true);
        }
        else{drawer.AddThemeStyleboxOverride("panel",Box(Paper,new("#b8a882"),13,14));SetMeta("watercolor_drawer_loaded",false);}
        middle.AddChild(drawer);
        drawer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        seaNotice=new SeaNotice{Name="SeaNotice",Read=ReadCrossing,Resume=ResumeSailing};
        middle.AddChild(seaNotice);
        seaNotice.Position=new Vector2(14,14);
        seaNotice.Size=new Vector2(414,80);
        feedback=new VoyageFeel{Name="VoyageFeel"};
        middle.AddChild(feedback);
        feedback.AnchorLeft=feedback.AnchorRight=.46f;
        feedback.AnchorTop=feedback.AnchorBottom=0;
        feedback.OffsetLeft=-135;feedback.OffsetRight=135;
        feedback.OffsetTop=10;feedback.OffsetBottom=67;
        feedback.BindSoundToggle(soundToggle);
        var inside=Col(drawer);
        var nav=Row(inside);
        Tab(nav,"harbor","HarborTab","航向");
        marketTab=Tab(nav,"market","MarketTab","交易");
        reportsTab=Tab(nav,"reports","ReportsTab","商情");
        Tab(nav,"offers","OffersTab","船單");
        deskScroll=new ScrollContainer{Name="ShipDeskScroll",SizeFlagsVertical=SizeFlags.ExpandFill,FollowFocus=true,
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};inside.AddChild(deskScroll);
        rail=Col(deskScroll);rail.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        harbor=Col(rail);course=Line(harbor,"",22,Gold);sail=Act(harbor,"SailButton","定航向",SetCourse);
        sail.AddThemeColorOverride("font_color",Cream);
        sail.AddThemeColorOverride("font_hover_color",Cream);
        sail.AddThemeColorOverride("font_focus_color",Cream);
        sail.AddThemeStyleboxOverride("normal",Box(Ink,new("#6c8e78"),9,6));
        sail.AddThemeStyleboxOverride("hover",Box(new("#375b49"),new("#ad9974"),9,6));
        var quay=Row(harbor);supply=Act(quay,"SupplyFive","補給五日",()=>Command(()=>Game.Refill(5)));wait=Act(quay,"WaitDay","等一天",WaitDay);
        refillRoute=Act(harbor,"SupplyForCourse","補足航程 +5 日",()=>{
            if(refillNeed>0&&!refillRoute.Disabled)Command(()=>Game.Refill(refillNeed));
        });
        journal=Col(rail);Line(journal,"航簿",21,Gold);
        AddDockSaveControls();AddCourierJournalControls();AddNorthChartJournal();AddRiverJournal();AddTideJournalControls();AddSurveyJournal();
        log=Line(journal,"",15,Ivory);log.Name="HarborLog";
        market=Col(rail);Line(market,"交易所",21,Gold);
        goods=Act(market,"GoodSelector","",()=>OpenPicker(false));
        goods.Alignment=HorizontalAlignment.Left;
        prices=Line(market,"",16,Ivory);
        var q=Row(market);Line(q,"件數",15,Muted,false);
        qtyMinus=Act(q,"QtyMinus","−",()=>quantity.Value--);
        quantity=new SpinBox{Name="TradeQuantity",MinValue=1,MaxValue=Game.Status.Capacity,Step=1,Value=1,CustomMinimumSize=new Vector2(85,0)};
        q.AddChild(quantity);
        var amountEntry=quantity.GetLineEdit();
        amountEntry.ContextMenuEnabled=false;
        amountEntry.AddThemeColorOverride("font_color",Ivory);
        amountEntry.AddThemeColorOverride("font_uneditable_color",Muted);
        amountEntry.AddThemeStyleboxOverride("normal",Box(new("#fbefd6"),new("#b39b72"),7,4));
        amountEntry.AddThemeStyleboxOverride("read_only",Box(new("#e4d9bd"),new("#b39b72"),7,4));
        quantity.ValueChanged+=_=>Refresh();
        qtyPlus=Act(q,"QtyPlus","＋",()=>quantity.Value++);
        var tr=Row(market);buy=Act(tr,"BuyOne","買進 [B]",()=>Trade(true));sell=Act(tr,"SellOne","賣出 [S]",()=>Trade(false));
        var quick=Row(market);
        qtyMin=Act(quick,"QtyMin","一件",()=>quantity.Value=1);
        buyMax=Act(quick,"BuyMax","買上限",()=>FillMaximum(true));
        sellMax=Act(quick,"SellMax","全賣量",()=>FillMaximum(false));
        tradeHint=Line(market,"",14,Gold);
        tradeHint.CustomMinimumSize=new Vector2(0,19);tradeHint.Name="TradeHint";
        var marketBookRow=Row(market);
        marketLedger=Act(marketBookRow,"MarketReceipts","碼頭近帳",()=>{receiptsOpen=!receiptsOpen;Refresh();});
        marketLedger.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        AddHallControls(marketBookRow);
        receipts=Line(market,"",14,Muted);
        reports=Col(rail);Line(reports,"船傳商情",21,Gold);
        reportGoods=Act(reports,"ReportGoodSelector","",()=>OpenPicker(true));
        reportGoods.Alignment=HorizontalAlignment.Left;
        freshReport=Line(reports,"",15,Gold);freshReport.Name="FreshReport";
        reportMark=Act(reports,"MarkFreshReport","標記港口",()=>{
            if(markedReport is {} q&&q.Port!=Game.Status.Port)Select(q.Port);
        });
        AddCrewReportControls();
        intel=Line(reports,"",15,Ivory);intel.Name="ReportCards";
        offers=Col(rail);
        var offerHeading=Row(offers);
        var offerLabel=Line(offerHeading,"船單",21,Gold,false);
        offerLabel.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        offerNext=Act(offerHeading,"OfferNext","下一張",NextOffer);
        offerCard=Line(offers,"",16,Ivory);offerCard.Name="OfferCard";
        var links=Row(offers);
        offerMarket=Act(links,"OfferMarket","查本港貨",()=>{
            if(Game.AtSea||Game.Offer is not {} order||order.DaysLeft<0)return;
            good=order.Good;quantity.Value=order.Units;Page("market");
        });
        offerPort=Act(links,"OfferPort","在海圖標交貨港",()=>{
            if(Game.Offer is {} order&&order.DaysLeft>=0)Select(order.Port);
        });
        offerDeliver=Act(offers,"OfferDeliver","交貨收銀",()=>{
            var receipt=Game.DeliverOffer();
            if(receipt.Ok)feedback.Traded("船單交貨",$"+{Money(receipt.Cents)} 銀 · 入帳",true);
            ShowEvent();Refresh();
        });
        offerDispatch=Line(offers,"",15,Muted);offerDispatch.Name="OfferDispatch";
        offerReceipt=Line(offers,"",14,Gold);
        offerArchive=Act(offers,"OfferArchive","看舊船單",ToggleOfferArchive);

        tavern=Col(rail);tavernHeading=Line(tavern,"望潮酒館",20,Gold);
        tavernName=Line(tavern,"",16,Ivory);
        var tavernTabs=Row(tavern);
        tavernQuoteTab=Act(tavernTabs,"TavernQuoteTab","打聽商情",()=>ShowTavernTopic(false));
        tavernPeopleTab=Act(tavernTabs,"TavernPeopleTab","人物與來信",()=>ShowTavernTopic(true));
        tavernQuoteTab.ToggleMode=tavernPeopleTab.ToggleMode=true;
        tavernQuoteTab.SizeFlagsHorizontal=tavernPeopleTab.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        tavernTalk=Col(tavern);tavernPeople=Col(tavern);
        noTavernStory=Line(tavernPeople,"眼下沒有新的來信或約定。",15,Muted);
        var topics=Row(tavernTalk);
        Act(topics,"TavernHold","看船上的貨",()=>{lookInHold=true;Refresh();});
        tavernSpecialty=Act(topics,"TavernSilk","談生絲",()=>{lookInHold=false;Refresh();});
        tavernQuote=Line(tavernTalk,"",15,Muted);tavernQuote.Name="TavernQuote";
        markTavernPort=Act(tavernTalk,"TavernMarkPort","在海圖標港",()=>{
            if(advisedPort.Length>0)Select(advisedPort);
        });
        var paperRow=Row(tavernTalk);
        berthToggle=Act(paperRow,"BerthNotes","離港紙條",()=>{berthOpen=!berthOpen;Refresh();});
        berthNext=Act(paperRow,"BerthNext","下一張",()=>{berthIndex++;Refresh();});
        berthNote=Line(tavernTalk,"",15,Muted);berthNote.Name="BerthNote";
        berthMark=Act(tavernTalk,"MarkRivalBerth","海圖標港",()=>{
            if(viewedBerth is {} note)Select(note.Port);
        });

        AddCourierTavernControls();
        AddCrewTavernControls();AddNorthChartTavern();AddRiverRoom();
        pantry=Col(rail);pantryTitle=Line(pantry,"月港補給碼頭",20,Gold);
        pantryStock=Line(pantry,"",16,Ivory);
        pantryBuy=Act(pantry,"YuegangBuySupplies","裝五日份",()=>Command(()=>Game.Refill(5)));

        var bottom=Row(body);
        routeStatus=Line(bottom,"",16,Cream,false);
        notice=Line(bottom,"",15,Pale,false);
        notice.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        notice.HorizontalAlignment=HorizontalAlignment.Right;
        notice.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
        AddTradeRouteButton(bottom);
        AddCabinSwitch(bottom);
        Act(bottom,"JournalTab","航簿 [L]",()=>Page("journal"));
        picker=new CargoPickerOverlay{Name="CargoPickerOverlay"};AddChild(picker);
        port=Game.Status.Port;if(YuegangHarborView.Supports(port))landing.Present(port,false);
        AddTideOverlay(middle);AddSurveyView(middle);AddCabinView();AddWorkshop();AddManilaRoom();AddMacauRoom();
        AddTradeRoutes();
        SetMeta("mode","free");ShowEvent();Refresh();
        if(landing.ArtLoaded)GD.Print("VOYAGE_YUEGANG_ART_READY");
        if(chart.ArtLoaded)GD.Print("VOYAGE_SEA_ART_READY");
        GD.Print("VOYAGE_FREE_READY");
    }
    void DeskTop()
    {
        deskScroll.ScrollVertical=0;
        deskScroll.SetDeferred("scroll_vertical",0);
    }
    void Page(string p)
    {
        picker.Close();
        bool changed=tab!=p;
        if(changed&&p=="tavern")intoTavernStory=PreferTavernStory();
        tab=p;detailsOpen=true;Refresh();
        if(changed)DeskTop();
    }

    bool PreferTavernStory()
    {
        string here=Game.Status.Port;
        return Game.LinCanBoard||Game.CourierLetter is {CanDeliver:true} or {CanReturn:true}||
            Game.NorthChart is {CanCarry:true} or {CanRelay:true}||
            (here=="hoian"&&Game.RiverLedger is {Phase:"pitch" or "active"});
    }

    void ShowTavernTopic(bool story)
    {
        intoTavernStory=story;Refresh();DeskTop();
    }
    void OpenOffers()
    {
        showExpiredPapers=false;
        // A chosen, feasible sheet stays pinned while comparing its market price.
        // Correct a stale default only when explicitly reopening the drawer, not on redraw.
        if(Game.Offer is not {} current||current.DaysLeft<0||current.EtaDays>current.DaysLeft)
            Game.SelectFirstOffer();
        Page("offers");
    }
    void ToggleDetails(){CloseHelm(true);picker.Close();detailsOpen=!detailsOpen;Refresh();}
    void OpenPicker(bool intelligence)
    {
        if(!intelligence&&Game.AtSea)return;
        var choices=intelligence?Game.Manifest():Game.Market().Select(row=>new FreeCargoChoice(row.Id,row.Name,row.Held)).ToArray();
        picker.Open(intelligence?reportGoods:goods,choices,intelligence?reportGood:good,intelligence,id=>{
            if(intelligence)
            {
                if(reportGood!=id)markedReport=null; // The active clipping is for one query, not every later lot.
                reportGood=id;
            }
            else good=id;
            Refresh();
        });
    }
    void Select(string id){port=id;deckOpen=false;landing.Hide();Page("harbor");}
    void EnterHarbor()
    {
        string here=Game.Status.Port;
        if(here=="manila"&&CanOpenManila){OpenManilaRoom();return;}
        if(here=="macau"&&CanOpenMacau){OpenMacauRoom();return;}
        if(!YuegangHarborView.Supports(here))return;
        landing.Present(here,false);detailsOpen=false;tab="harbor";picker.Close();Refresh();DeskTop();
    }
    void ReturnChart(){deckOpen=false;landing.Hide();detailsOpen=false;tab="harbor";picker.Close();Refresh();DeskTop();}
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
        if(receipt.Ok)feedback.Traded(buying?"買入入艙":"賣出清點",
            (buying?"−":"+")+Money(receipt.Cents)+(buying?" 銀 · 支出":" 銀 · 入帳"),!buying);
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
    void ShowEvent()
    {
        if(Game.LastEvent is not {} e)return;
        eventKind=e.Kind;
        bool newEvent=eventBook.Count==0||eventBook[^1]!=e;
        if(newEvent)
        {
            eventBook.Add(e);
            if(eventBook.Count>8)eventBook.RemoveAt(0);
        }
        notice.Text=e.Kind switch{
            "welcome"=>"月港開市",
            "arrival"=>"已靠港",
            "encounter"=>"遇船 · 暫停",
            "departure" or "turn"=>"已定航向",
            "offer-sold"=>"交貨完成",
            "offer-news"=>"船單更新",
            _=>e.Message
        };
        if(e.Kind=="arrival")
        {
            seaNotice.Dismiss();
            if(newEvent)feedback.Arrived(Game.PortName(Game.Status.Port));
            paused=true;picker.Close();port=Game.Status.Port;tab="harbor";DeskTop();
            berthIndex=0;berthOpen=false;
            if(YuegangHarborView.Supports(port)){landing.Present(port,true);detailsOpen=false;}
            else {landing.Hide();detailsOpen=true;}
        }
        else if(e.Kind=="tide-event")
        {
            paused=true;picker.Close();seaNotice.Dismiss();notice.Text="霧潮 · 等候決定";
        }
        else if(e.Kind=="encounter"&&Game.LastEncounter is {} contact)
        {
            recentCrossing=contact;crossingDay=e.Day;
            lastCrossingDecision=contact.NeedsDecision;
            bool canRead=contact.Changes.Length>0||contact.NewOffers.Length>0;
            if(contact.NeedsDecision)
            {
                paused=true;picker.Close();decisionCrossings++;
                var picked=contact.NewOffers.FirstOrDefault(x=>x.BuyerId==contact.DecisionBuyerId);
                var quote=contact.Changes.FirstOrDefault(x=>x.NeedsDecision);
                string choice=picked!=null?$"{picked.GoodName}船單・{picked.PortName}，期限還有 {picked.DaysLeft} 日":
                    quote!=null?$"{quote.PortName}・{quote.GoodName} 報價有變":"有可取捨的新商情";
                notice.Text="新訊 · 已暫停";
                seaNotice.Display("遇船｜"+contact.PartnerName,choice,true,canRead,
                    picked!=null?"收貨期限 "+picked.DueDate:quote!=null?QuoteEvidence(quote):"",contact.PartnerId);
            }
            else
            {
                ambientCrossings++;
                notice.Text="遇船 · 航向不變";
                var quote=contact.Changes.FirstOrDefault();
                var sheet=contact.NewOffers.FirstOrDefault();
                string caption=quote!=null?$"{quote.PortName}・{quote.GoodName} {Money(quote.BidCents)}/件，不停航":
                    sheet!=null?$"{sheet.PortName}・{sheet.GoodName}船單，不停航":"無新貨訊，繼續航行";
                seaNotice.Display("過船｜"+contact.PartnerName,caption,false,canRead,
                    quote!=null?QuoteEvidence(quote):sheet!=null?"收貨期限 "+sheet.DueDate:"",contact.PartnerId);
            }
        }
    }
    static string QuoteEvidence(FreeEncounterChange q)=>
        q.OldDate is {} previous&&q.OldAgeAtArrival is int old
            ?$"{previous} → {q.Date}　到港報齡 {old}→{q.AgeAtArrival} 日"
            :$"{q.Date}　到港報齡 {q.AgeAtArrival} 日";

    void ResumeSailing()
    {
        if(!Game.AtSea||Game.TideChoice!=null||surveyShowing||helmOpen||cabinOpen)return;
        paused=false;seaNotice.Dismiss();Refresh();
    }
    void ToggleSailing()
    {
        if(!Game.AtSea)return;
        if(paused)ResumeSailing();
        else {paused=true;Refresh();}
    }
    void ReadCrossing()
    {
        if(recentCrossing is not {} contact)return;
        askLin=false; // J is a request for the latest encounter, not the draft estimates.
        DeskTop();
        // First prefer the exact actionable buyer from the same meeting; never leave the old selection showing.
        if(contact.DecisionBuyerId.Length>0&&Game.SelectOffer(contact.DecisionBuyerId))
        {
            markedReport=null;showExpiredPapers=false;Page("offers");return;
        }
        if(contact.Changes.FirstOrDefault() is {} quote)
        {
            markedReport=quote;markedReportDay=crossingDay;reportGood=quote.Good;Page("reports");return;
        }
        foreach(var o in contact.NewOffers)
            if(Game.SelectOffer(o.BuyerId)){markedReport=null;showExpiredPapers=false;Page("offers");return;}
        Page("journal");
    }
    void ArrangeStage(bool inHarbor)
    {
        // A port illustration may give the drawer its own strip. Opening it on a live chart overlays
        // the open ocean on the right; its navigation projection, labels and ships never reflow.
        chartPanel.OffsetRight=inHarbor&&detailsOpen?-374:0;
        drawer.AnchorLeft=1;drawer.AnchorRight=1;
        drawer.AnchorTop=inHarbor?0:.28f;drawer.AnchorBottom=1;
        drawer.OffsetLeft=-366;drawer.OffsetRight=0;
        drawer.OffsetTop=0;drawer.OffsetBottom=inHarbor?0:-62;
        drawer.Visible=detailsOpen;
    }
    void SetCourse()
    {
        if(sail.Disabled)return;
        CommitCourse(port);
    }
    void CommitCourse(string target)
    {
        port=target;
        bool departed=!Game.AtSea;
        var r=Game.SetCourse(port);
        if(r.Ok&&departed&&Game.AtSea)feedback.LeftPort(Game.PortName(port));
        if(r.Ok){phase=0;paused=false;landing.Hide();detailsOpen=false;seaNotice.Dismiss();}
        ShowEvent();Refresh();
    }
    void WaitDay(){if(Game.Status.Port!=""){Game.Tick();notice.Text="潮水換了一輪。";ShowEvent();Refresh();}}
    public override void _Process(double delta)
    {
        PollBerthBackup();
        if(leaving){if(pendingBerthBackup==null){Leave();return;}return;}
        if(paused||!Game.AtSea)return;
        if(deckStage.Visible)deckClock+=delta;
        phase+=delta*speed/1.6;
        while(phase>=1&&!paused&&Game.AtSea){phase-=1;Game.Tick();ShowEvent();if(paused)phase=0;Refresh();}
        frame+=delta;if(frame>=.07){frame=0;UpdateShips();}
    }
    void UpdateShips(){ships=Game.Ships(phase);chart.Ships=ships;chart.Course=Game.ActiveCourse(phase);chart.QueueRedraw();DrawDeckMotion();}
    void Refresh()
    {
        var s=Game.Status;bool dock=s.Port.Length>0;
        bool composed=YuegangHarborView.Supports(s.Port);
        if(!composed&&landing.Visible)landing.Hide();
        bool inHarbor=composed&&landing.Visible;
        bool indoors=inHarbor&&YuegangHarborView.SupportsTavern(s.Port)&&tab=="tavern";
        landing.ToggleRoom(indoors,inHarbor&&tab=="market");
        if(!inHarbor&&(tab is "tavern" or "supplies"))tab="harbor";
        RefreshDeck(inHarbor);RefreshHelm(s);RefreshFullSail();RefreshCabin();RefreshWorkshop();RefreshManila();RefreshMacauRoom();seaNotice.ReadingPlan(helmOpen||cabinOpen||workshopOpen||manilaOpen||macauOpen);sail.Visible=!inHarbor;
        ArrangeStage(inHarbor);details.Text=detailsOpen?"收起 [D]":"船務 [D]";
        portTitle.Text="月港信局";
        foreach(var pair in tabButtons)pair.Value.SetPressedNoSignal(pair.Key==tab);
        harbor.Visible=tab=="harbor";market.Visible=tab=="market";reports.Visible=tab=="reports";offers.Visible=tab=="offers";
        tavern.Visible=inHarbor&&tab=="tavern";pantry.Visible=inHarbor&&tab=="supplies";journal.Visible=tab=="journal";
        RefreshTradeRoutes(dock);
        enterHarbor.Visible=composed&&!inHarbor||CanOpenManila||CanOpenMacau;
        if(enterHarbor.Visible)enterHarbor.Text=CanOpenManila?"河口收貨所 [H]":CanOpenMacau?"藍花寄棧 [H]":"入"+Game.PortName(s.Port)+" [H]";
        if(tavern.Visible)RefreshTavern();
        RefreshDockSave(dock);RefreshCourier();RefreshTide();RefreshSurvey();RefreshNorthChart();RefreshRiver();
        tavernTalk.Visible=!intoTavernStory;tavernPeople.Visible=intoTavernStory;
        tavernQuoteTab.SetPressedNoSignal(!intoTavernStory);tavernPeopleTab.SetPressedNoSignal(intoTavernStory);
        SetMeta("tavern_topic",intoTavernStory?"people":"quotes");
        if(pantry.Visible)
        {
            pantryTitle.Text=Game.PortName(s.Port)+"補給碼頭";
            long fee=5L*World.SupplyCents;
            pantryStock.Text=$"船糧還有 {s.Supplies} 日。\n五日份 {Money(fee)}，裝船不必等潮。";
            pantryBuy.Disabled=s.Supplies>115||s.Cash<fee;
            if(pantryBuy.Disabled)pantryStock.Text+=s.Supplies>115?"\n船上放不下五日份。":"\n船銀不足。";
        }
        SetMeta("harbor_landing",inHarbor);SetMeta("harbor_art_ready",landing.ArtLoaded);
        SetMeta("harbor_port",inHarbor?s.Port:"");SetMeta("indoor_tavern",indoors);
        SetMeta("harbor_tavern_art_ready",indoors&&landing.TavernRoomLoaded);
        SetMeta("harbor_market_art_ready",inHarbor&&tab=="market"&&landing.MarketRoomLoaded);
        SetMeta("tavern_room_port",indoors?s.Port:"");
        SetMeta("keeper_art_ready",indoors&&landing.KeeperLoaded);
        SetMeta("chart_art_ready",chart.ArtLoaded);SetMeta("details_open",detailsOpen);
        if(offers.IsVisibleInTree())RefreshOffer(dock);
        else SetOfferMeta(Game.Offer);
        chart.Selected=port;UpdateShips();
        clock.Text=s.Date.Replace(" 年 ",".").Replace(" 月 ",".").Replace(" 日","")+$"  ·  {s.Season}";
        account.Text=$"銀 {Money(s.Cash)}     貨 {s.Cargo}/{s.Capacity}     糧 {s.Supplies} 日";
        pause.Disabled=dock||Game.TideChoice!=null||surveyShowing||helmOpen;pause.Text=paused?"續航":"暫停";speedButton.Text=$"×{speed} [F]";
        routeStatus.Text=dock?"泊於 "+Game.PortName(s.Port):"航向 "+Game.PortName(s.Destination)+$"　餘 {s.Remaining} 日";
        var place=Game.Ports.First(p=>p.Id==port);bool same=dock&&s.Port==port;
        int eta=same?0:Game.DaysTo(port);
        string detail=same?"特產 "+place.Specialty:s.Supplies>=eta
            ?$"預計到港餘糧 {s.Supplies-eta} 日":$"尚缺船糧 {eta-s.Supplies} 日";
        course.Text=place.Name+(same?"　／　停泊":$"　／　約 {eta} 日")+System.Environment.NewLine+detail;
        sail.Text=dock?"起錨前往 "+place.Name:"改航 "+place.Name;sail.Disabled=Game.TideChoice!=null||same||(!dock&&s.Destination==port);
        wait.Disabled=supply.Disabled=!dock;
        int targetSupply=Math.Min(120,eta+5);
        refillNeed=dock&&!same&&eta<=120?Math.Max(0,targetSupply-s.Supplies):0;
        refillRoute.Visible=dock&&!same&&refillNeed>0;
        refillRoute.Disabled=!refillRoute.Visible||s.Cash<(long)refillNeed*World.SupplyCents;
        refillRoute.Text=$"補足航程 +{Math.Max(0,targetSupply-eta)} 日｜{refillNeed} 日 · {Money((long)refillNeed*World.SupplyCents)}";
        SetMeta("course_refill_days",refillNeed);
        if(journal.IsVisibleInTree())
        {
            var visited=Game.Visits.Select(v=>v.Port).Distinct().Count();
            string harbors=string.Join("  ",Game.Visits.TakeLast(5).Select(v=>$"{v.Name}・{v.Day}日"));
            var line=System.Environment.NewLine;
            log.Text=$"已到訪 {visited}/{Game.Ports.Count} 港"+line+harbors+line+line+
                string.Join(line+line,eventBook.AsEnumerable().Reverse().Select(e=>$"第 {e.Day} 日　{e.Message}"));
        }
        var item=Game.Market().FirstOrDefault(x=>x.Id==good);
        var manifest=Game.Manifest();
        var trading=manifest.First(x=>x.Id==good);
        var reading=manifest.First(x=>x.Id==reportGood);
        goods.Text=$"{trading.Name}　船上 {trading.Held}  ▾";
        reportGoods.Text=$"{reading.Name} · 船上 {reading.Held}  ▾";
        CargoIllustrations.Set(goods,CargoIllustrations.Load(good));
        CargoIllustrations.Set(reportGoods,CargoIllustrations.Load(reportGood));
        int n=(int)quantity.Value;var preview=Game.TradePreview(good,n);
        goods.Disabled=!dock;quantity.Editable=dock;
        qtyMin.Disabled=qtyMinus.Disabled=!dock||n<=1;
        qtyPlus.Disabled=!dock||n>=Math.Max(1,Math.Max(preview.MaxBuy,preview.MaxSell));
        buy.Disabled=!dock||preview.BuyCents==null;sell.Disabled=!dock||preview.SellCents==null;
        buyMax.Disabled=!dock||preview.MaxBuy<=0;sellMax.Disabled=!dock||preview.MaxSell<=0;
        prices.Text=item==null?"海上無交易所，靠港後開市。":
            $"{n} 件　買 {(preview.BuyCents is long bc?Money(bc):"—")}　賣 {(preview.SellCents is long sc?Money(sc):"—")}"+
            $"\n單件　買 {Money(item.AskCents)}　賣 {Money(item.BidCents)}　庫存 {item.Stock}";
        tradeHint.Text=(!dock||preview.BuyCents!=null)?"":preview.MaxBuy>0?$"這筆 {n} 件，剩餘可買 {preview.MaxBuy} 件。":
            EmptyBuyHint(Game.TradePreview(good,1).BuyBlock);
        RefreshHall(dock);
        receipts.Visible=receiptsOpen;
        marketLedger.Text=receiptsOpen?"收起近帳":"碼頭近帳";
        if(receiptsOpen)
        {
            var listed=Game.HarborReceipts();
            receipts.Text=listed.Length==0?"本港尚無近期成交。":string.Join("\n",listed);
        }
        if(markedReport is {} update&&update.Good==reportGood&&update.Port!=s.Port)
        {
            int there=Game.DaysTo(update.Port);
            int elapsed=Math.Max(0,s.Day-markedReportDay);
            int sailingAge=update.AgeNow+elapsed+there;
            string prior=update.OldDate is {} oldStamp&&update.OldAgeAtArrival is int oldAge
                ?System.Environment.NewLine+$"前報 {oldStamp} ・ 報齡 {oldAge+elapsed+there-update.EtaDays}→{sailingAge} 日":"";
            freshReport.Text=$"抄報｜{update.PortName} · {update.GoodName} {Money(update.BidCents)}/件"+
                System.Environment.NewLine+$"{update.Date} ・ {update.CarrierName}　到港報齡 {sailingAge} 日"+prior;
            freshReport.Show();reportMark.Visible=update.Port!=s.Destination;
            reportMark.Text="標記 "+update.PortName;
        }
        else {freshReport.Hide();reportMark.Hide();}
        RefreshCrew();
        noTavernStory.Visible=!tavernPeople.GetChildren().OfType<Control>().Any(x=>x!=noTavernStory&&x.Visible);
        var comparison=Game.CompareReports(reportGood,port);
        var focus=comparison.FirstOrDefault(x=>x.Focused);
        intel.Text=(comparison.Length==0?"尚無船傳報價。":"")+string.Join("\n\n",comparison.Select(q=>
            $"{(q.Focused?"◆ ":"")}{q.PortName}　約 {q.DaysToPort} 天"+
            (q.BidCents is int bid?$"　收 {Money(bid)}\n{q.Date} ・ {q.Source}\n報齡 {q.AgeNow} 天 → 到港約 {q.AgeAtArrival} 天":"\n未知：尚無已送達的報價")));
        var anchor=Game.Ships(0).First(x=>x.Player);SetMeta("player_lat",anchor.Lat);SetMeta("player_lon",anchor.Lon);
        SetMeta("report_count",Game.Reports().Length);SetMeta("moving_ships",ships.Count(x=>x.Port==""));
        SetMeta("trade_qty",n);SetMeta("buy_max",preview.MaxBuy);SetMeta("sell_max",preview.MaxSell);
        SetMeta("buy_preview_cents",preview.BuyCents??-1);SetMeta("sell_preview_cents",preview.SellCents??-1);
        SetMeta("report_good",reportGood);SetMeta("report_focus",focus?.Port??"");
        SetMeta("report_focus_known",focus?.BidCents!=null);SetMeta("report_focus_eta",focus?.DaysToPort??-1);
        SetMeta("report_focus_age_at_arrival",focus?.AgeAtArrival??-1);
        SetMeta("port",s.Port);SetMeta("destination",s.Destination);SetMeta("day",s.Day);SetMeta("cargo",s.Cargo);SetMeta("capacity",s.Capacity);SetMeta("cash_cents",s.Cash);SetMeta("supplies",s.Supplies);SetMeta("paused",paused);SetMeta("speed",speed);SetMeta("selected_port",port);SetMeta("event_kind",eventKind);SetMeta("ship_count",ships.Length);
        SetMeta("ambient_crossings",ambientCrossings);SetMeta("decision_crossings",decisionCrossings);
        SetMeta("last_crossing_decision",lastCrossingDecision);
        SetMeta("inspected_ship",chart.InspectedShip);
        ExportInputTrace.Hits(this,details,marketTab,reportsTab,goods,reportGoods);
    }
    void RefreshTavern()
    {
        string here=Game.Status.Port;
        bool local=here=="yuegang";
        var skin=HarborSkin.ByPort[here];
        string topic=skin.Topic;
        tavernSpecialty.Text="談"+Game.Manifest().First(g=>g.Id==topic).Name;
        var clue=local?Game.YuegangClue(lookInHold):null;
        string cargo=clue?.Good??(lookInHold?Game.Manifest().Where(g=>g.Held>0).OrderByDescending(g=>g.Held).FirstOrDefault()?.Id:null)??topic;
        var chosen=Game.Manifest().First(g=>g.Id==cargo);
        var q=local?clue?.Lead:Game.CompareReports(cargo).FirstOrDefault(r=>r.BidCents.HasValue);
        tavernHeading.Text=local?skin.Tavern:skin.Place+skin.Tavern;
        tavernName.Text=here switch {
            "yuegang"=>$"{clue?.Keeper}｜「先看報的日子。」",
            "tayouan"=>"林淺｜「皮要過秤，船報要看日子。」",
            "macau"=>"拱門掌櫃｜「瓷怕打碎，訊怕太舊。」",
            "manila"=>"藍門掌櫃｜「糖好聞，先看船還等不等。」",
            "hoian"=>"阮氏蓮｜「沉香要乾，報紙要新。兩樣都別捂在艙底。」",
            _=>"岩瀨源｜「貨秤不會說假話，紙會老。」"
        };
        string subject=lookInHold&&chosen.Held>0?$"船上有 {chosen.Name} {chosen.Held} 件。":$"想找{chosen.Name}的買家？";
        tavernQuote.Text=q?.BidCents is int bid
            ?$"{subject}\n{q.PortName} 的舊報：每件收 {Money(bid)}。\n{q.Date} ・ {q.Source}\n約 {q.DaysToPort} 天；到港時報齡 {q.AgeAtArrival} 天。"
            :$"{subject}\n手上還沒有別港的報。等船帶消息來，再談行情。";
        advisedPort=q?.Port??"";
        markTavernPort.Disabled=q==null;
        markTavernPort.Text=q==null?"沒有已知港口可標":"海圖標記 "+q.PortName;
        SetMeta("tavern_good",cargo);SetMeta("tavern_source",q?.Source??"");
        SetMeta("tavern_quote_day",q?.Date??"");
        RefreshBerthPaper(local);
    }

    void RefreshBerthPaper(bool local)
    {
        var papers=local?Game.YuegangDepartures():Array.Empty<FreeRivalDeparture>();
        SetMeta("rival_note_count",papers.Length);
        SetMeta("rival_note_visible",local&&berthOpen);
        berthToggle.Visible=local;
        berthToggle.Text=berthOpen?"收起離港紙條":"離港紙條";
        berthNote.Visible=local&&berthOpen;
        berthNext.Visible=local&&berthOpen&&papers.Length>1;
        berthMark.Visible=local&&berthOpen&&papers.Length>0;
        viewedBerth=null;
        if(!local||!berthOpen)return;
        if(papers.Length==0){berthNote.Text="這幾日沒見到競商裝貨離港。";return;}
        berthIndex%=papers.Length;
        var note=papers[berthIndex];viewedBerth=note;
        string observedName=RivalFace.Of(note.RivalId) is {} person?$"{person.Captain}（{note.RivalName}）":note.RivalName;
        berthNext.Text=$"下一張 {berthIndex+1}/{papers.Length}";
        berthMark.Text="海圖標記 "+note.PortName;
        string timing=note.HasSupplies?note.ArrivalLeadDays switch {
            >0=>$"我船估早 {note.ArrivalLeadDays} 日",
            <0=>$"我船估晚 {-note.ArrivalLeadDays} 日",
            _=>"我船估同日到"
        }:"現有補給不足";
        berthNote.Text=$"{observedName}　{note.DepartureDate}\n裝 {note.GoodName} {note.Units} 件。起錨時往{note.PortName}，可能改道。"+
            $"\n原估 {note.RivalPlannedArrivalDate} 靠港；{timing}。"+
            (note.SharesCargo?"\n同貨；若對方先賣，櫃檯開價可能變。":"");
        SetMeta("rival_note_port",note.Port);
    }
    static string EmptyBuyHint(string cause)=>cause.Contains("交易窗",StringComparison.Ordinal)
        ?"本窗買入額度已用完。":"目前不能買："+cause+"。";
    FreeBuyerOffer[] PaperShelf()=>Game.Offers().Where(o=>(o.DaysLeft<0)==showExpiredPapers).ToArray();
    void ToggleOfferArchive()
    {
        showExpiredPapers=!showExpiredPapers;
        var listed=PaperShelf();
        if(listed.FirstOrDefault() is {} first)Game.SelectOffer(first.BuyerId);
        Refresh();DeskTop();
    }
    void NextOffer()
    {
        var shelf=PaperShelf();
        if(shelf.Length==0)return;
        string? selected=Game.Offer?.BuyerId;
        int current=Array.FindIndex(shelf,x=>x.BuyerId==selected);
        Game.SelectOffer(shelf[(current+1)%shelf.Length].BuyerId);
        Refresh();
    }
    void RefreshOffer(bool dock)
    {
        var all=Game.Offers();
        int old=all.Count(x=>x.DaysLeft<0);
        var shelf=all.Where(x=>(x.DaysLeft<0)==showExpiredPapers).ToArray();
        int current=Array.FindIndex(shelf,x=>x.BuyerId==Game.Offer?.BuyerId);
        var o=current>=0?shelf[current]:null;
        bool active=o!=null&&o.DaysLeft>=0&&o.State!="expired";
        offerNext.Visible=shelf.Length>1||(current<0&&shelf.Length>0);
        offerNext.Text=current<0?"打開可用船單":$"下一張 {current+1}/{shelf.Length}";
        offerArchive.Visible=showExpiredPapers||old>0;
        offerArchive.Text=showExpiredPapers?"回現行船單":$"看過期船單（{old}）";
        offerDispatch.Text=o?.Dispatch??"";
        offerDispatch.Visible=offerDispatch.Text.Length!=0;
        SetMeta("offer_sheet_count",all.Length);
        SetMeta("offer_archive_open",showExpiredPapers);
        offerMarket.Disabled=!active||!dock;offerPort.Disabled=!active;
        offerDeliver.Disabled=o?.CanDeliver!=true;
        offerReceipt.Text=Game.LastOfferResult??"";
        offerReceipt.Visible=offerReceipt.Text.Length>0&&
            (active||showExpiredPapers||Game.LastEvent?.Kind=="offer-sold");
        if(o==null)offerCard.Text=shelf.Length>0?"有未閱讀的船單。":
            showExpiredPapers?"沒有留下的過期船單。":"眼下沒有新船單。照自己的路走，有船傳新單再看。";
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
        SetOfferMeta(o);
    }
    void SetOfferMeta(FreeBuyerOffer? o)
    {
        SetMeta("offer_buyer_id",o?.BuyerId??"");
        SetMeta("offer_good",o?.Good??"");SetMeta("offer_port",o?.Port??"");
        SetMeta("offer_due_in",o?.DaysLeft??-1);SetMeta("offer_total_cents",o?.TotalCents??0);
        SetMeta("offer_can_deliver",o?.CanDeliver??false);SetMeta("offer_result",Game.LastOfferResult??"");
    }
    public override void _Input(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true,Echo:false} k)return;
        if(macauOpen)
        {
            if(k.Keycode is Key.H or Key.Escape)CloseMacauRoom();
            else if(k.Keycode==Key.F11)ToggleFullscreen();
            else if(k.Keycode==Key.Tab)CycleMacauFocus(k.ShiftPressed);
            else if(k.Keycode is Key.Enter or Key.Space)
            {
                var active=GetViewport().GuiGetFocusOwner();
                if(active!=null&&macauRoom.IsAncestorOf(active))return;
                macauExit.GrabFocus();
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(manilaOpen)
        {
            if(k.Keycode is Key.H or Key.Escape)CloseManilaRoom();
            else if(k.Keycode==Key.F11)ToggleFullscreen();
            else if(k.Keycode==Key.Tab)CycleManilaFocus(k.ShiftPressed);
            else if(k.Keycode is Key.Enter or Key.Space)
            {
                var active=GetViewport().GuiGetFocusOwner();
                if(active!=null&&manilaRoom.IsAncestorOf(active))return;
                manilaExit.GrabFocus();
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(workshopOpen)
        {
            if(k.Keycode==Key.Escape)CloseWorkshop();
            else if(k.Keycode==Key.F11)ToggleFullscreen();
            else if(k.Keycode==Key.Tab)CycleWorkshopFocus(k.ShiftPressed);
            else if(k.Keycode is Key.Enter or Key.Space)
            {
                var active=GetViewport().GuiGetFocusOwner();
                if(active!=null&&workshopView.IsAncestorOf(active))return;
                workshopExit.GrabFocus();
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(cabinOpen)
        {
            if(k.Keycode is Key.C or Key.Escape)CloseCabin(true);
            else if(k.Keycode==Key.F11)ToggleFullscreen();
            else if(k.Keycode==Key.Tab)CycleCabinFocus(k.ShiftPressed);
            else if(k.Keycode is Key.Enter or Key.Space)
            {
                var active=GetViewport().GuiGetFocusOwner();
                if(active!=null&&cabin.IsAncestorOf(active))return;
                cabinExit.GrabFocus();
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(Game.TideChoice!=null)
        {
            // Resolving a paused event always requires an explicit choice, not pressing Space again.
            if(k.Keycode==Key.Key1)ResolveTide("direct");
            else if(k.Keycode==Key.Key2)ResolveTide("shelter");
            else if(k.Keycode==Key.K)ToggleDeck();
            GetViewport().SetInputAsHandled();return;
        }
        if(surveyShowing)
        {
            if(k.Keycode is Key.Escape or Key.Space)CloseSurvey();
            GetViewport().SetInputAsHandled();return;
        }
        if(helmOpen&&k.Keycode is (Key.G or Key.Space or Key.Escape))
        {
            ToggleHelm();GetViewport().SetInputAsHandled();return;
        }
        if(picker.Visible)
        {
            if(k.Keycode==Key.Escape){picker.Close();GetViewport().SetInputAsHandled();}
            return;
        }
        if(GetViewport().GuiGetFocusOwner() is LineEdit)return;
        switch(k.Keycode){case Key.Space:if(!Game.AtSea)return;ToggleSailing();break;
        case Key.V:if(!Game.AtSea)return;CloseHelm(false);ToggleSurveyWatch();break;
        case Key.F:speed=speed==1?3:speed==3?8:1;Refresh();break;
        case Key.Escape:if(!landing.Visible&&!deckOpen)return;ReturnChart();break;
        case Key.K:if(!Game.AtSea)return;ToggleDeck();break;
        case Key.C:ToggleCabin();break;
        case Key.G:if(!deckOpen||!Game.AtSea)return;ToggleHelm();break;
        case Key.U:if(!deckOpen||!Game.AtSea)return;UseFullSail();break;
        case Key.H:if(!(CanOpenMacau||CanOpenManila||YuegangHarborView.Supports(Game.Status.Port))||landing.Visible)return;EnterHarbor();break;
        case Key.D:ToggleDetails();break;case Key.L:Page("journal");break;
        case Key.J:if(recentCrossing is null)return;ReadCrossing();break;
        case Key.B:if(tab!="market"||!detailsOpen)return;Trade(true);break;
        case Key.S:if(tab!="market"||!detailsOpen)return;Trade(false);break;case Key.R:Page("reports");break;case Key.O:OpenOffers();break;default:return;}
        GetViewport().SetInputAsHandled();
    }

    // Dock save and optional courier conversation share actual Core state.

    Button saveDock=null!;
    Label saveDockFeedback=null!;
    Label berthBackupFeedback=null!;
    Task? pendingBerthBackup;
    string backupArrival="";
    bool sawOpenSea,leaving;

    void AddDockSaveControls()
    {
        var controls=Row(journal);
        saveDock=Act(controls,"SaveDock","存下停泊",SaveDock);
        saveDockFeedback=Line(journal,"手動停泊存檔不會被開新局或靠港備份覆蓋。",14,Muted);
        berthBackupFeedback=Line(journal,"另有一份靠港備份；只記真正到港的一刻。",14,Muted);
    }

    void RefreshDockSave(bool dock)
    {
        saveDock.Disabled=!dock;
        saveDock.TooltipText=dock?"保存此刻的銀、貨與航線；不會等潮。":"靠港後才可存檔。";
        if(!dock){sawOpenSea=true;return;}
        if(!sawOpenSea)return;
        sawOpenSea=false;
        BackupThisArrival();
    }

    void BackupThisArrival()
    {
        PollBerthBackup();
        // Always observe an earlier write, even if a sharp change of course docks again first.
        if(pendingBerthBackup is {} previous)
            _=previous.ContinueWith(task=>{_=task.Exception;},TaskScheduler.Default);
        try
        {
            pendingBerthBackup=Game.QueueBerthBackup(FirstVoyageView.DockSaveDirectory());
            backupArrival=$"{Game.PortName(Game.Status.Port)}，{Game.Status.Date}";
            berthBackupFeedback.Text="正在記下這次靠港…";
        }
        catch(Exception e) when(IsSaveError(e))
        {
            pendingBerthBackup=null;
            berthBackupFeedback.Text="這次靠港未能備份；之前的好檔未更動。";
        }
    }

    void PollBerthBackup()
    {
        if(pendingBerthBackup is not {IsCompleted:true} finished)return;
        pendingBerthBackup=null;
        if(finished.IsCompletedSuccessfully)
            berthBackupFeedback.Text=$"靠港備份：{backupArrival}。到港後的改動請另按手動保存。";
        else
        {
            _=finished.Exception;
            berthBackupFeedback.Text="這次靠港未能備份；之前的好檔未更動。";
        }
    }

    static bool IsSaveError(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException;

    void ReturnTitle()
    {
        if(leaving)return;
        leaving=true;paused=true;
        if(pendingBerthBackup==null)Leave();
    }

    void SaveDock()
    {
        if(Game.AtSea)return;
        try
        {
            Game.SaveAtDock(FirstVoyageView.DockSaveDirectory());
            saveDockFeedback.Text=$"已保存：{Game.PortName(Game.Status.Port)}，{Game.Status.Date}。可回標題續玩。";
            notice.Text="已保存本次停泊";
        }
        catch(Exception e) when(IsSaveError(e))
        {
            saveDockFeedback.Text="未能保存這次停泊；舊檔未被取代。";
            notice.Text=saveDockFeedback.Text;
        }
    }

    VBoxContainer courierPanel=null!;
    Label courierWords=null!,courierDeadline=null!,courierJournal=null!;
    Button askEarlyCourier=null!,takeLetter=null!,leaveLetter=null!,deliverLetter=null!,returnMessage=null!,markRecipient=null!;

    void AddCourierTavernControls()
    {
        askEarlyCourier=Act(tavernPeople,"CourierAskRoute","問沈照汐：往大員有口信嗎？",()=>{
            if(!Game.CourierLetterAction("ask-route"))return;
            ShowEvent();Refresh();
            if(takeLetter.IsVisibleInTree())takeLetter.GrabFocus();
        });
        courierPanel=Col(tavernPeople);
        Line(courierPanel,"一封不必接的信",18,Gold);
        courierWords=Line(courierPanel,"",16,Ivory);
        courierWords.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        courierDeadline=Line(courierPanel,"",14,Muted);
        var actions=Row(courierPanel);
        takeLetter=Act(actions,"CourierAccept","收信",()=>CourierAction("accept"));
        leaveLetter=Act(actions,"CourierDecline","不順路",()=>CourierAction("decline"));
        deliverLetter=Act(actions,"CourierDeliver","交給林淺",()=>CourierAction("deliver"));
        returnMessage=Act(actions,"CourierRelay","捎回口信",()=>CourierAction("return"));
        markRecipient=Act(actions,"CourierMark","海圖標大員",()=>{
            if(Game.CourierLetter is {Phase:"sealed"} letter)Select(letter.RecipientPort);
        });
        courierPanel.Hide();
    }

    void AddCourierJournalControls()
    {
        courierJournal=Line(journal,"",15,Gold);
        courierJournal.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        courierJournal.Hide();
    }

    void CourierAction(string action)
    {
        if(!Game.CourierLetterAction(action))return;
        ShowEvent();
        Refresh();
    }

    void RefreshCourier()
    {
        askEarlyCourier.Visible=Game.CanAskCourier;
        var live=Game.CourierLetter;
        bool localTurn=live is not null&&live.Speaker.Length>0;
        courierPanel.Visible=localTurn;
        courierJournal.Visible=live is {Phase:"sealed" or "delivered" or "expired"};
        if(live is null)
        {
            SetMeta("courier_phase","");
            return;
        }
        SetMeta("courier_phase",live.Phase);
        if(localTurn)
        {
            courierWords.Text=$"{live.Speaker}：「{live.Message}」";
            if(live.WitnessedReceipt is {} receipt&&live.Place==live.RecipientPort)
                courierWords.Text+=$"\n碼頭已成交：{receipt.Date}　{receipt.Rival}{(receipt.Sold?"賣出":"買進")}{receipt.GoodName} {receipt.Units} 件。";
            courierDeadline.Text=(live.Phase is "sealed" or "invitation")&&live.DueDate is {} by
                ?$"收信至 {by}（含當日）。"+(live.Place==live.RecipientPort?"已抵達大員。":$"約 {live.EtaDays} 日可到大員。"):"";
            takeLetter.Visible=live.CanAccept;
            leaveLetter.Visible=live.CanDecline;
            deliverLetter.Visible=live.CanDeliver;
            returnMessage.Visible=live.CanReturn;
            markRecipient.Visible=live.Phase=="sealed"&&live.Place!=live.RecipientPort;
        }
        courierJournal.Text=live.Phase switch
        {
            "sealed"=>$"沈照汐的信：{live.DueDate} 前（含當日）交給大員的林淺；餘 {live.DaysLeft} 日，航程約 {live.EtaDays} 日。",
            "delivered"=>"林淺已收信。下趟回月港時，可將口信帶給沈照汐。",
            "expired"=>"這封信錯過收信日，不必為它折返。",
            _=>""
        };
    }
}
