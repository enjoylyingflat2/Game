using System;
using System.Globalization;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

/// <summary>Paper, marks and controls only. Prices, estimates and account balances come from Core.</summary>
public partial class FirstVoyageView : Control
{
    static readonly string[] Stages=["quotes","cargo","departure","encounter","reroute","arrival","settlement"];
    static readonly string[] Captions=["讀報","配貨","出港","遇船","選航向","入港","對帳"];
    static readonly Color Paper=new("#f3e6c8"), DarkInk=new("#15343d"), QuietInk=new("#4b5751"),
        Stroke=new("#c9b58b"), Red=new("#8e392d"), RedDark=new("#612921"), White=new("#fff2d1"),
        Brass=new("#f3c981"), Pale=new("#cbd5c6"), Night=new("#233e35");
    FirstVoyage? _trip;
    Window.ModeEnum priorWindowMode=Window.ModeEnum.Windowed;
    FirstVoyageRound _round=FirstVoyageRound.Opening;
    VoyageChart _chart=null!;
    Label _kicker=null!,_heading=null!,_dispatch=null!,_status=null!;
    VBoxContainer _detail=null!;
    HBoxContainer _orders=null!;
    readonly Label[] _stamps=new Label[Stages.Length];
    TextureRect? _cover;
    PanelContainer _paper=null!;
    Control _margins=null!,_masthead=null!,_stageStrip=null!;
    SystemFont? _coverFace;
    Texture2D? _captainPortrait;
    bool _coverMode;
    const string CoverPath="res://Art/Intro/cover-b.webp";

    public override void _Ready()
    {
        _chart=GetNode<VoyageChart>("%Chart");
        _kicker=GetNode<Label>("%Kicker");_heading=GetNode<Label>("%Heading");
        _dispatch=GetNode<Label>("%Dispatch");_status=GetNode<Label>("%Status");
        _detail=GetNode<VBoxContainer>("%Detail");_orders=GetNode<HBoxContainer>("%Orders");
        _paper=GetNode<PanelContainer>("%Paper");
        _margins=GetNode<Control>("Margins");
        _masthead=GetNode<Control>("Margins/Body/Masthead");
        _stageStrip=GetNode<Control>("%Stages");
        PrepareCover();
        const string captainPath="res://Art/People/ji-xingzhou-portrait-b.webp";
        if(ResourceLoader.Exists(captainPath))_captainPortrait=GD.Load<Texture2D>(captainPath);
        _kicker.AddThemeColorOverride("font_color",Red);
        _heading.AddThemeColorOverride("font_color",DarkInk);
        _dispatch.AddThemeColorOverride("font_color",QuietInk);
        var bar=GetNode<HBoxContainer>("%Stages");
        for(int i=0;i<_stamps.Length;i++)
        {
            var stamp=Words($"{i+1:D2}   {Captions[i]}",14,Pale);
            stamp.HorizontalAlignment=HorizontalAlignment.Center;
            stamp.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            stamp.CustomMinimumSize=new Vector2(0,30);
            stamp.VerticalAlignment=VerticalAlignment.Center;
            bar.AddChild(stamp);_stamps[i]=stamp;
        }
        try
        {
            _round=FirstVoyageRound.ParseArguments(OS.GetCmdlineUserArgs());
            ShowTitle();
            GD.Print("VOYAGE_DEMO_TITLE_READY");
        }
        catch(Exception e){ShowFailure(e);}
    }

    void PrepareCover()
    {
        _paper.AddThemeStyleboxOverride("panel",Box(Paper,Stroke,1,3,0,0));
        if(!ResourceLoader.Exists(CoverPath)||GD.Load<Texture2D>(CoverPath) is not {} paint)return;
        _cover=new TextureRect { Name="WatercolorCover",Texture=paint,Visible=false,
            MouseFilter=MouseFilterEnum.Ignore,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered };
        AddChild(_cover);MoveChild(_cover,0);
        _cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _coverFace=new SystemFont { FontNames=["Noto Serif CJK TC","PMingLiU","Songti TC","Microsoft JhengHei","Noto Sans CJK TC"] };
        GD.Print("VOYAGE_COVER_ART_READY");
    }

    void LayoutTitle(bool title)
    {
        _coverMode=title&&_cover!=null;
        if(!title){openingStrip?.Hide();backupStrip?.Hide();}
        if(_cover!=null)_cover.Visible=_coverMode;
        _margins.OffsetLeft=_coverMode?61:32;
        _margins.OffsetTop=_coverMode?108:20;
        _margins.Show();
        _masthead.Visible=_stageStrip.Visible=_chart.Visible=!_coverMode;
        _paper.SizeFlagsHorizontal=_coverMode?SizeFlags.ShrinkBegin:SizeFlags.ExpandFill;
        _paper.SizeFlagsVertical=_coverMode?SizeFlags.ShrinkBegin:SizeFlags.Fill;
        _paper.CustomMinimumSize=new Vector2(_coverMode?464:530,0);
        _paper.AddThemeStyleboxOverride("panel",_coverMode
            ?Box(Colors.Transparent,Colors.Transparent,0,0,0,0)
            :Box(Paper,Stroke,1,3,0,0));
        _kicker.AddThemeColorOverride("font_color",_coverMode?new Color("#714536"):Red);
        _heading.AddThemeColorOverride("font_color",_coverMode?Night:DarkInk);
        _dispatch.AddThemeColorOverride("font_color",_coverMode?Night:QuietInk);
        if(_coverMode&&_coverFace!=null)_heading.AddThemeFontOverride("font",_coverFace);
        else _heading.RemoveThemeFontOverride("font");
    }

    static Label Words(string text,int size,Color color)
    {
        var l=new Label { Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart,MouseFilter=MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",color);
        return l;
    }
    static StyleBoxFlat Box(Color fill,Color outline,int width,int corners,float insetX,float insetY)
    {
        var style=new StyleBoxFlat { BgColor=fill,BorderColor=outline,BorderWidthTop=width,BorderWidthBottom=width,
            BorderWidthLeft=width,BorderWidthRight=width,CornerRadiusTopLeft=corners,CornerRadiusTopRight=corners,
            CornerRadiusBottomLeft=corners,CornerRadiusBottomRight=corners,ContentMarginLeft=insetX,ContentMarginRight=insetX,
            ContentMarginTop=insetY,ContentMarginBottom=insetY };
        return style;
    }
    static string Money(long cents)=>(cents/100m).ToString("0.00",CultureInfo.InvariantCulture);
    static string Source(string id)=>id switch
    {
        "coast1"=>"一號信船", "coast2"=>"二號信船", "coast3"=>"沿岸商船", "coast4"=>"回航信船",
        "ink"=>"墨澗信局", "coral"=>"珊枝商號", "brass"=>"銅汀行",
        "manila"=>"馬尼拉港", "tayouan"=>"大員港", "yuegang"=>"月港", _=>id
    };
    static void Clear(Node parent)
    {
        foreach(var child in parent.GetChildren()){parent.RemoveChild(child);child.QueueFree();}
    }
    void MarkSteps(int current)
    {
        for(int i=0;i<_stamps.Length;i++)
        {
            _stamps[i].AddThemeColorOverride("font_color",i==current?White:i<current?Brass:Pale);
            _stamps[i].AddThemeStyleboxOverride("normal",Box(i==current?RedDark:Night,i==current?Red:Pale,
                i==current?1:0,2,0,0));
        }
    }
    private int originIndex;
    private PanelContainer? openingStrip;
    private Button? backupStrip;

    Button? ShowBackupShortcut(bool visible)
    {
        if(backupStrip!=null){RemoveChild(backupStrip);backupStrip.QueueFree();backupStrip=null;}
        if(!visible)return null;
        var button=new Button{Name="FreeBerthBackup",Text="讀靠港備份",TooltipText="另開最後一次真正靠港；不會改動手動存檔。",
            MouseDefaultCursorShape=CursorShape.PointingHand,FocusMode=FocusModeEnum.All};
        button.AddThemeFontSizeOverride("font_size",15);
        button.AddThemeStyleboxOverride("normal",Box(Paper,Stroke,1,5,10,3));
        button.AddThemeStyleboxOverride("hover",Box(new Color("#faeed1"),Red,1,5,10,3));
        button.AddThemeColorOverride("font_color",DarkInk);
        button.AddThemeColorOverride("font_hover_color",DarkInk);
        button.AddThemeColorOverride("font_focus_color",DarkInk);
        AddChild(button);
        button.AnchorTop=button.AnchorBottom=1;
        button.OffsetLeft=_coverMode?62:32;button.OffsetRight=button.OffsetLeft+160;
        button.OffsetTop=-194;button.OffsetBottom=-160;
        button.Pressed+=()=>ResumeAtDock(true);
        return backupStrip=button;
    }

    Button AddOpeningChoice()
    {
        // This optional strip must not change the minimum height of the main title actions.
        if(openingStrip!=null){RemoveChild(openingStrip);openingStrip.QueueFree();}
        openingStrip=new PanelContainer{Name="FreeOriginRow"};
        openingStrip.AddThemeStyleboxOverride("panel",Box(new Color("#f3e5c9eb"),Stroke,1,6,12,6));
        AddChild(openingStrip);
        openingStrip.AnchorTop=openingStrip.AnchorBottom=1;
        openingStrip.OffsetLeft=_coverMode?62:32;openingStrip.OffsetRight=480;
        openingStrip.OffsetTop=-152;openingStrip.OffsetBottom=-108;
        var row=new HBoxContainer();
        row.AddThemeConstantOverride("separation",8);
        openingStrip.AddChild(row);
        var title=Words("出身",15,DarkInk);
        title.AutowrapMode=TextServer.AutowrapMode.Off;
        row.AddChild(title);
        var pick=new Button{Name="FreeOriginChoice",CustomMinimumSize=new Vector2(154,32),FocusMode=FocusModeEnum.All,
            TooltipText="按一下換出身；只微調起手資源。",MouseDefaultCursorShape=CursorShape.PointingHand};
        pick.AddThemeFontSizeOverride("font_size",15);
        pick.AddThemeStyleboxOverride("normal",Box(Paper,Stroke,1,5,10,3));
        pick.AddThemeStyleboxOverride("hover",Box(new Color("#faeed1"),Red,1,5,10,3));
        pick.AddThemeColorOverride("font_color",DarkInk);
        pick.AddThemeColorOverride("font_hover_color",DarkInk);
        pick.AddThemeColorOverride("font_focus_color",DarkInk);
        
        row.AddChild(pick);
        var brief=Words("",14,DarkInk);
        brief.AutowrapMode=TextServer.AutowrapMode.Off;
        brief.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
        brief.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        row.AddChild(brief);
        void Present()
        {
            var origin=FreeVoyage.StartingOrigins[originIndex];
            pick.Text=origin.Name+" ↻";
            brief.Text=$"{Money(origin.Cash)} 銀・{origin.Supplies} 日糧・{origin.Capacity} 艙";
            SetMeta("opening_origin",origin.Id);
        }
        pick.Pressed+=()=>{originIndex=(originIndex+1)%FreeVoyage.StartingOrigins.Count;Present();};
        Present();
        return pick;
    }

    void ShowTitle()
    {
        _trip=null;LayoutTitle(true);Clear(_detail);MarkSteps(-1);
        SetMeta("stage_id","title");SetMeta("finished",false);SetMeta("arrived","");
        SetMeta("cash_cents",-1);SetMeta("cargo_units",0);SetMeta("day",-1);SetMeta("supplies",-1);
        SetMeta("round_key",_round.Key);SetMeta("round_seed",_round.Seed);SetMeta("net_cents",0);
        _chart.ShowRoute("title","");
        _kicker.Text=_coverMode?"東海與南洋　　海商手記":"月港信局    ／    一封海上來信";
        _heading.Text="月港信局";
        _heading.AddThemeFontSizeOverride("font_size",_coverMode?76:56);
        _dispatch.Text=_coverMode?"趁漲潮離港。下一封信，海上才知道。":"潮起月港，今日往何處去？";
        _dispatch.AddThemeFontSizeOverride("font_size",23);
        if(_coverMode)_detail.AddChild(Words("於六港之間買貨、競價、追趕一張還來得及的船單。",16,Night));
        else
        {
            _detail.AddChild(Words("選港、挑貨，從月港起錨。",22,DarkInk));
            _detail.AddChild(Words("第一次掌舵，可先走一趟首航教學。",16,QuietInk));
        }
        var originPick=AddOpeningChoice();
        _status.Text="六港商路　｜　季風與信船";
        bool saved=FreeVoyage.HasDockSave(DockSaveDirectory());
        bool backup=FreeVoyage.HasBerthBackup(DockSaveDirectory());
        var backupPick=ShowBackupShortcut(saved&&backup);
        SetActions(saved||backup?["自由航行","首航教學",saved?"續玩存檔":"續玩靠港"]:["自由航行","首航教學"],i=>{
            if(i==1)StartVoyage(0);
            else if(i==2)ResumeAtDock(!saved);
            else OpenFree();
        });
        var firstAction=_orders.GetNode<Button>("Action0");
        var lastAction=_orders.GetNode<Button>(saved||backup?"Action2":"Action1");
        // The actions still cycle by arrows; Tab also reaches the optional origin selector.
        firstAction.FocusPrevious=firstAction.GetPathTo((Button?)backupPick??originPick);
        lastAction.FocusNext=lastAction.GetPathTo(originPick);
        originPick.FocusNext=originPick.GetPathTo(backupPick??firstAction);
        originPick.FocusPrevious=originPick.GetPathTo(lastAction);
        if(backupPick!=null){backupPick.FocusPrevious=backupPick.GetPathTo(originPick);backupPick.FocusNext=backupPick.GetPathTo(firstAction);}
        ExportInputTrace.Hits(this,firstAction);
    }
    internal static string DockSaveDirectory()=>ProjectSettings.GlobalizePath("user://voyage-saves");

    void ResumeAtDock(bool backup)
    {
        try
        {
            var json=WorldResources.DefaultJson();var path=DockSaveDirectory();
            OpenFree(backup?FreeVoyage.LoadBerthBackup(json,path):FreeVoyage.LoadDockSave(json,path));
        }
        catch(Exception e) when(e is System.IO.IOException || e is System.IO.InvalidDataException || e is UnauthorizedAccessException)
        { _dispatch.Text="這份存檔無法讀取；檔案未改動。可讀另一份，或開新旅程。"; }
    }

    void OpenFree(FreeVoyage? restored=null)
    {
        try
        {
            int seed=restored is null?FreeSeed():0;
            var view=new FreeSailingView {Name="FreeView", Game=restored??new FreeVoyage(WorldResources.DefaultJson(),seed,FreeVoyage.StartingOrigins[originIndex].Id),
                ToggleFullscreen=ToggleGameWindow};
            if(restored is null)SetMeta("free_seed",seed);
            else RemoveMeta("free_seed");
            SetMeta("free_resumed",restored!=null);
            SetMeta("free_origin",view.Game.Origin.Id);
            view.Leave=()=>{RemoveChild(view);view.QueueFree();ShowTitle();};
            _margins.Hide();openingStrip?.Hide();backupStrip?.Hide();if(_cover!=null)_cover.Hide();SetMeta("stage_id","free");AddChild(view);
            view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        catch(Exception e){ShowFailure(e);}
    }
    static int FreeSeed()
    {
        const string prefix="--voyage-seed=";
        var seed=Array.Find(OS.GetCmdlineUserArgs(),a=>a.StartsWith(prefix,StringComparison.Ordinal));
        if(seed is null)return System.Security.Cryptography.RandomNumberGenerator.GetInt32(1,int.MaxValue);
        if(int.TryParse(seed[prefix.Length..],NumberStyles.Integer,CultureInfo.InvariantCulture,out var fixedSeed))return fixedSeed;
        throw new ArgumentException("自由航行的種子須為 32 位元整數。");
    }

    void ToggleGameWindow()
    {
        var w=GetWindow();
        if(w.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen)
            w.Mode=priorWindowMode;
        else
        {
            priorWindowMode=w.Mode==Window.ModeEnum.Maximized?Window.ModeEnum.Maximized:Window.ModeEnum.Windowed;
            w.Mode=Window.ModeEnum.Fullscreen;
        }
    }

    public override void _Input(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true,Echo:false,Keycode:Key.F11})return;
        ToggleGameWindow();
        GetViewport().SetInputAsHandled();
    }

    void StartVoyage(int _)
    {
        try { _trip=new FirstVoyage(WorldResources.DefaultJson(),_round);Refresh(); }
        catch(Exception e){ShowFailure(e);}
    }
    void ShowFailure(Exception e)
    {
        _trip=null;LayoutTitle(false);SetMeta("stage_id","error");SetMeta("finished",false);
        Clear(_detail); _heading.Text="無法開啟航海簿"; _dispatch.Text=$"請確認遊戲資料與版本。\n{e.Message}";
        SetActions(["回標題"],_=>ShowTitle());GD.PushError(e.ToString());
    }
    void Click(int choice)
    {
        if(_trip is null)return;
        if(_trip.Finished){_round=_round.Next();ShowTitle();return;}
        try { _trip.Choose(choice);Refresh(); }
        catch(Exception e){ShowFailure(e);}
    }
    void Refresh()
    {
        if(_coverMode)LayoutTitle(false);
        var trip=_trip??throw new InvalidOperationException("尚未開始首航");
        var d=trip.Dashboard;var stage=trip.StageId;
        SetMeta("stage_id",stage);SetMeta("finished",trip.Finished);SetMeta("arrived",trip.ArrivalPortId);
        SetMeta("cash_cents",d.CashCents);SetMeta("cargo_units",d.CargoUnits);SetMeta("day",d.Day);SetMeta("supplies",d.Supplies);
        SetMeta("net_cents",trip.Settlement?.NetCents??0);
        _chart.ShowRoute(stage,trip.ArrivalPortId);
        var step=Array.IndexOf(Stages,stage);
        MarkSteps(step);
        _kicker.Text=$"{d.Year} 年  ·  第 {d.Day} 日     ／     {Captions[step]}";
        _heading.Text=trip.Title;_heading.AddThemeFontSizeOverride("font_size",30);
        _dispatch.Text=trip.Summary;_dispatch.AddThemeFontSizeOverride("font_size",17);
        _status.Text=$"現金 {Money(d.CashCents)}   ｜   生絲 {d.CargoUnits} 件   ｜   補給 {d.Supplies} 日";
        Clear(_detail);
        switch(stage)
        {
            case "quotes":
                AddCaptainOpening();
                break;
            case "cargo":
                _detail.AddChild(Words($"空艙 {d.FreeCapacity} 件   ／   可用現金 {Money(d.CashCents)}",18,DarkInk));break;
            case "departure":
                if(trip.DepartureEstimate is {} t)
                {
                    Row("進貨實付",Money(trip.PurchaseCents));Row("按舊價估售",Money(t.ExpectedSale));
                    Row("預估補給",Money(t.SailingCost));Row("出港預估淨利",Money(t.NetCents),true);
                    Row($"第 {t.QuoteDay} 日行情",Source(t.Source));
                }
                break;
            case "encounter":
                _detail.AddChild(Words("海圖的朱紅標記是信船交會處（示意）。",17,Red));
                break;
            case "reroute":
                var cards=new HBoxContainer { Name="Comparison" };
                cards.AddThemeConstantOverride("separation",8);_detail.AddChild(cards);
                var routes=trip.RouteReports();
                foreach(var port in new[]{"tayouan","manila"})
                    AddCard(cards,Array.Find(routes,report=>report.PortId==port),port,d.Day);
                _detail.AddChild(Words("以同一批貨重算全航程淨利；到港後還要按實價交易。",14,QuietInk));
                break;
            case "arrival":
                _detail.AddChild(Words($"待出貨：生絲 {d.CargoUnits} 件",18,Red));break;
            case "settlement":
                if(trip.Settlement is {} r)
                {
                    Row($"到港 · {r.PortName}",$"{r.Days} 日／{r.Units} 件");
                    Row("貨款實收",$"+{Money(r.SalesCents)}");
                    Row("進貨實付",$"−{Money(r.PurchaseCents)}");
                    Row("補給耗用",$"−{Money(r.SupplyCents)}");
                    Row("全航實際淨利",Money(r.NetCents),true);
                    Row("原出港估算／選線時估算",$"{Money(r.OriginalForecastCents)} ／ {Money(r.ChosenForecastCents)}");
                    _status.Text=$"局號 {_round.Key}/{_round.Seed}   ｜   現金 {Money(d.CashCents)}";
                }
                break;
        }
        SetActions(trip.Finished?["再玩一趟"]:trip.Actions,Click);
    }
    void AddCaptainOpening()
    {
        if(_captainPortrait==null)
        {
            _detail.AddChild(Words("先看報價是第幾天的，再想離靠岸還有多遠。",16,Red));
            return;
        }
        var row=new HBoxContainer{Name="CaptainOpening"};
        row.AddThemeConstantOverride("separation",14);
        _detail.AddChild(row);
        row.AddChild(new TextureRect{Name="CaptainPortrait",Texture=_captainPortrait,
            CustomMinimumSize=new Vector2(138,176),MouseFilter=MouseFilterEnum.Ignore,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered});
        var copy=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ShrinkCenter};
        row.AddChild(copy);
        copy.AddChild(Words("紀行舟　／　海信號船長",18,Red));
        copy.AddChild(Words("「先看報價是第幾天的，再想離靠岸還有多遠。」",17,DarkInk));
    }

    void Row(string label,string value,bool accent=false)
    {
        Color color=accent?Red:DarkInk;
        var row=new HBoxContainer();_detail.AddChild(row);
        var head=Words(label,accent?19:16,color);
        head.SizeFlagsHorizontal=SizeFlags.ExpandFill;row.AddChild(head);
        var data=Words(value,accent?20:16,color);data.AutowrapMode=TextServer.AutowrapMode.Off;
        data.HorizontalAlignment=HorizontalAlignment.Right;row.AddChild(data);
    }
    static void AddCard(HBoxContainer cards,RouteReport? route,string port,int today)
    {
        bool near=port=="tayouan";
        var card=new PanelContainer { Name=near?"TaiouanCard":"ManilaCard",SizeFlagsHorizontal=SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel",Box(near?new Color("#f0d9af"):new Color("#fbefd4"),Stroke,1,3,12,9));
        cards.AddChild(card);
        var content=new VBoxContainer();content.AddThemeConstantOverride("separation",2);card.AddChild(content);
        content.AddChild(Words(near?"大員  ·  改往近港":"馬尼拉  ·  原定遠港",18,near?Red:DarkInk));
        if(route is null)
        {
            content.AddChild(Words("尚無船送來報價",15,QuietInk));
            return;
        }
        string price=Money(route.BidCents)+"／件";
        if(route.DepartureBidCents is int old) price=$"{Money(old)} → {Money(route.BidCents)}／件";
        var bid=Words(price,21,near?DarkInk:Red);bid.Name="RouteBid";content.AddChild(bid);
        var evidence=Words($"第 {route.QuoteDay} 日 · {today-route.QuoteDay} 天前\n由{Source(route.Source)}帶來",14,QuietInk);
        evidence.Name="QuoteEvidence";content.AddChild(evidence);
        content.AddChild(Words($"尚需 {route.DaysLeft} 日 · 補給 {Money(route.SuppliesLeftCents)}",14,DarkInk));
        content.AddChild(Words($"估計本航淨利 {Money(route.IndicativeNetCents)}",15,DarkInk));
    }
    void SetActions(string[] labels,Action<int> action)
    {
        Clear(_orders);
        var buttons=new Button[labels.Length];
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;
            bool primary=i==0;
            var b=new Button { Name=$"Action{i}",Text=labels[i],CustomMinimumSize=new Vector2(0,46),
                SizeFlagsHorizontal=SizeFlags.ExpandFill,FocusMode=FocusModeEnum.All,MouseDefaultCursorShape=CursorShape.PointingHand };
            b.AddThemeFontSizeOverride("font_size",17);
            b.AddThemeStyleboxOverride("normal",Box(primary?RedDark:Paper,primary?Red:Stroke,1,3,9,3));
            b.AddThemeStyleboxOverride("hover",Box(primary?Red:new Color("#faeed1"),Red,2,3,9,3));
            b.AddThemeStyleboxOverride("pressed",Box(Red,RedDark,1,3,9,3));
            b.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,new Color("#b76632"),3,5,0,0));
            b.AddThemeColorOverride("font_color",primary?White:DarkInk);
            b.AddThemeColorOverride("font_hover_color",primary?White:DarkInk);
            b.AddThemeColorOverride("font_focus_color",primary?White:DarkInk);
            b.AddThemeColorOverride("font_pressed_color",White);
            if(_coverMode)
            {
                var quiet=new Color(.94f,.89f,.76f,.9f);
                b.AddThemeStyleboxOverride("normal",Box(primary?RedDark:quiet,new Color("#ba9f6d"),1,7,14,5));
                b.AddThemeStyleboxOverride("hover",Box(primary?Red:Paper,Brass,2,7,14,5));
                b.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,new Color("#fbf3d9"),2,8,0,0));
                b.AddThemeColorOverride("font_color",primary?White:DarkInk);
                b.AddThemeColorOverride("font_hover_color",primary?White:DarkInk);
                b.AddThemeColorOverride("font_focus_color",primary?White:DarkInk);
            }
            b.Pressed+=()=>action(index);
            _orders.AddChild(b);buttons[i]=b;
        }
        for(int i=0;i<buttons.Length;i++)
        {
            var here=buttons[i];
            var next=here.GetPathTo(buttons[(i+1)%buttons.Length]);
            var previous=here.GetPathTo(buttons[(i+buttons.Length-1)%buttons.Length]);
            here.FocusNeighborRight=next;here.FocusNext=next;
            here.FocusNeighborLeft=previous;here.FocusPrevious=previous;
        }
        if(buttons.Length>0)buttons[0].GrabFocus();
    }
}
