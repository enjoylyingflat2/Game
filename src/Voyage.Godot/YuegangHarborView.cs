using System;
using Godot;

namespace Voyage.Presentation;

/// <summary>One raster for this trial harbor. Facilities remain actual focusable Godot controls.</summary>
public partial class YuegangHarborView : Control
{
    public Action Market=null!,Tavern=null!,Supplies=null!,Chart=null!;
    public bool ArtLoaded {get;private set;}
    const string ArtPath="res://Art/Yuegang/harbor-b.webp";
    static readonly Color Ink=new("#233b45"), Paper=new("#f7e9cb"), Gold=new("#f5c77d");
    Label landingBadge=null!;
    PanelContainer badgeBand=null!;
    Tween? arrival;

    public override void _Ready()
    {
        ClipContents=true;
        var baseColor=new ColorRect{Color=Ink,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(baseColor);baseColor.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Texture2D? painting=ResourceLoader.Exists(ArtPath)?GD.Load<Texture2D>(ArtPath):null;
        ArtLoaded=painting!=null;
        var art=new TextureRect{Texture=painting,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(art);art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // A neutral blank mounting board for unshipped development checkouts; not substitute artwork.
        if(!ArtLoaded)
        {
            var pending=Text("月港水彩底圖尚未裝入",19,Paper);
            pending.HorizontalAlignment=HorizontalAlignment.Center;
            Anchored(pending,.13f,.3f,.87f,.3f,0,0,0,36);
        }

        var top=Band("#223944",.94f);
        Anchored(top,0,0,1,0,12,12,-12,0);
        var bar=new HBoxContainer();bar.AddThemeConstantOverride("separation",10);top.AddChild(bar);
        var title=Text("月 港   ／   漲 潮 埠",23,Paper);
        title.SizeFlagsHorizontal=SizeFlags.ExpandFill;bar.AddChild(title);
        var back=Door("YuegangBackChart","回海圖／航向 [Esc]",Chart,true);
        bar.AddChild(back);

        DoorAt("YuegangMarket","交易所",Market,.12f,.70f);
        DoorAt("YuegangTavern","望潮酒館",Tavern,.36f,.56f);
        DoorAt("YuegangSupplies","補給碼頭",Supplies,.85f,.79f);

        badgeBand=Band("#223944",.92f);
        Anchored(badgeBand,.04f,1,.96f,1,0,-58,0,-12);
        landingBadge=Text("已泊月港",16,Gold);badgeBand.AddChild(landingBadge);
    }

    public void Present(bool confirmedArrival)
    {
        Show();
        arrival?.Kill();
        landingBadge.Text=confirmedArrival?"纜繩已繫好　／　靠泊月港":"已泊月港　／　可沿碼頭下船";
        badgeBand.Modulate=Colors.White;
        if(!confirmedArrival)return;
        // A single warm acknowledgement during berthing, not a second continuously rendered layer.
        badgeBand.Modulate=new Color(1.16f,1.03f,.83f,.35f);
        arrival=CreateTween().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        arrival.TweenProperty(badgeBand,"modulate",Colors.White,.68);
    }

    static Label Text(string title,int size,Color color)
    {
        var l=new Label{Text=title,VerticalAlignment=VerticalAlignment.Center,MouseFilter=MouseFilterEnum.Ignore};
        l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",color);
        return l;
    }

    void Anchored(Control child,float left,float top,float right,float bottom,float l,float t,float r,float b)
    {
        AddChild(child);
        child.AnchorLeft=left;child.AnchorTop=top;child.AnchorRight=right;child.AnchorBottom=bottom;
        child.OffsetLeft=l;child.OffsetTop=t;child.OffsetRight=r;child.OffsetBottom=b;
    }

    static PanelContainer Band(string color,float alpha)
    {
        var p=new PanelContainer{MouseFilter=MouseFilterEnum.Ignore};
        p.AddThemeStyleboxOverride("panel",Box(new Color(new Color(color),alpha),new Color("#bd9e72"),9,6));
        return p;
    }

    void DoorAt(string id,string title,Action action,float x,float y)
    {
        var button=Door(id,title,action);
        Anchored(button,x,y,x,y,-60,0,60,42);
    }

    static Button Door(string id,string title,Action action,bool back=false)
    {
        var b=new Button{Name=id,Text=title,MouseDefaultCursorShape=CursorShape.PointingHand};
        if(!back)b.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        b.AddThemeFontSizeOverride("font_size",back?16:19);
        b.AddThemeColorOverride("font_color",Paper);
        b.AddThemeColorOverride("font_hover_color",Colors.White);
        b.AddThemeColorOverride("font_pressed_color",Colors.White);
        b.AddThemeStyleboxOverride("normal",Box(new Color(back?"#72533d":"#243d48"),new Color("#d4b382"),14,10));
        b.AddThemeStyleboxOverride("hover",Box(new Color("#405d61"),Gold,14,10));
        b.AddThemeStyleboxOverride("pressed",Box(new Color("#614737"),Gold,14,10));
        b.Pressed+=action;
        return b;
    }

    static StyleBoxFlat Box(Color fill,Color border,float h,float v)=>new(){
        BgColor=fill,BorderColor=border,BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,
        CornerRadiusTopLeft=4,CornerRadiusTopRight=4,CornerRadiusBottomLeft=4,CornerRadiusBottomRight=4,
        ContentMarginLeft=h,ContentMarginRight=h,ContentMarginTop=v,ContentMarginBottom=v
    };
}
