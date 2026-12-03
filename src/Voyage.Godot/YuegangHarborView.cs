using System;
using System.Collections.Generic;
using Godot;

namespace Voyage.Presentation;

/// <summary>One raster for this trial harbor. Facilities remain actual focusable Godot controls.</summary>
public partial class YuegangHarborView : Control
{
    public Action Market=null!,Tavern=null!,Supplies=null!,Chart=null!;
    public Action BackToDock=()=>{};
    public string PortId {get;private set;}="yuegang";
    public bool TavernRoomLoaded=>roomArt.Texture!=null;
    public bool KeeperLoaded=>integratedKeeper||keeper.Texture!=null;
    public static bool SupportsTavern(string id)=>id is "yuegang" or "tayouan";
    public static bool Supports(string id)=>id is "yuegang" or "tayouan";
    TextureRect exterior=null!,roomArt=null!,keeper=null!;
    Label title=null!,pending=null!;
    Button exitRoom=null!;
    bool inRoom,integratedKeeper;
    string artRoomPort="";
    string loadedPort="";
    public bool ArtLoaded {get;private set;}
    const string ArtPath="res://Art/Yuegang/harbor-b.webp";
    static readonly Color Ink=new("#233e35"), Paper=new("#f7e9cb"), Gold=new("#f5c77d");
    Label landingBadge=null!;
    PanelContainer badgeBand=null!;
    Tween? arrival;
    Vector2 sourceSize=new(1280,960);
    readonly List<(Button Control,Vector2 Point)> doors=new(3);

    public override void _Ready()
    {
        ClipContents=true;
        var baseColor=new ColorRect{Color=Ink,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(baseColor);baseColor.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        exterior=Backdrop(TextureRect.StretchModeEnum.KeepAspectCovered);
        roomArt=Backdrop(TextureRect.StretchModeEnum.KeepAspectCovered);roomArt.Hide();
        keeper=new TextureRect{ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore};
        Anchored(keeper,.62f,.38f,.94f,.94f,0,0,0,0);keeper.Hide();
        pending=Text("",19,Paper);pending.HorizontalAlignment=HorizontalAlignment.Center;
        Anchored(pending,.13f,.3f,.87f,.3f,0,0,0,36);

        var top=Band("#233e35",.91f);
        Anchored(top,0,0,1,0,12,12,-12,0);
        var bar=new HBoxContainer();bar.AddThemeConstantOverride("separation",10);top.AddChild(bar);
        title=Text("月港　／　漲潮埠",22,Paper);
        title.SizeFlagsHorizontal=SizeFlags.ExpandFill;bar.AddChild(title);
        var back=Door("YuegangBackChart","回海圖 [Esc]",Chart,true);
        bar.AddChild(back);
        exitRoom=Door("TavernBackToDock","回碼頭",()=>{ToggleRoom(false);BackToDock();},true);
        bar.AddChild(exitRoom);exitRoom.Hide();

        DoorAt("YuegangMarket","交易所",Market,.12f,.70f);
        DoorAt("YuegangTavern","望潮酒館",Tavern,.36f,.56f);
        DoorAt("YuegangSupplies","補給碼頭",Supplies,.85f,.79f);

        badgeBand=Band("#233e35",.88f);
        Anchored(badgeBand,0,1,0,1,12,-48,218,-12);
        landingBadge=Text("已泊月港",15,Gold);badgeBand.AddChild(landingBadge);
        Resized+=PlaceDoors;
        ConfigurePort("yuegang");
    }

    TextureRect Backdrop(TextureRect.StretchModeEnum stretch)
    {
        var texture=new TextureRect{ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=stretch,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(texture);texture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);return texture;
    }
    static Texture2D? LoadArt(string path)=>ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
    void ConfigurePort(string port)
    {
        if(loadedPort==port)return;
        PortId=loadedPort=port;
        bool second=port=="tayouan";
        exterior.Texture=LoadArt(second?"res://Art/Ports/tayouan/harbor.webp":ArtPath);
        ArtLoaded=exterior.Texture!=null;sourceSize=exterior.Texture?.GetSize()??new Vector2(1280,960);
        exterior.StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered;
        string prefix=second?"Tayouan":"Yuegang";
        var points=second?new Vector2[]{new(.15f,.62f),new(.535f,.55f),new(.74f,.65f)}:
            new Vector2[]{new(.12f,.70f),new(.36f,.56f),new(.85f,.79f)};
        string[] suffixes=["Market","Tavern","Supplies"];
        for(int i=0;i<doors.Count;i++)
        {
            var door=doors[i].Control;door.Name=prefix+suffixes[i];doors[i]=(door,points[i]);
        }
        doors[1].Control.Text=second?"港邊酒館":"望潮酒館";
        ToggleRoom(false);PlaceDoors();
    }

    public void ToggleRoom(bool show)
    {
        inRoom=show&&SupportsTavern(PortId);
        if(inRoom&&artRoomPort!=PortId)
        {
            artRoomPort=PortId;
            bool moon=PortId=="yuegang";
            roomArt.Texture=LoadArt(moon?"res://Art/Yuegang/tavern-host.webp":"res://Art/Ports/tayouan/tavern-host.webp");
            integratedKeeper=roomArt.Texture!=null;
            keeper.Texture=null;
            if(!integratedKeeper&&moon)
            {
                roomArt.Texture=LoadArt("res://Art/Yuegang/tavern.webp");
                keeper.Texture=LoadArt("res://Art/Yuegang/tavern-keeper.png");
            }
        }
        roomArt.Visible=inRoom;keeper.Visible=inRoom&&!integratedKeeper&&keeper.Texture!=null;exterior.Visible=!inRoom;
        exitRoom.Visible=inRoom;badgeBand.Visible=!inRoom;
        foreach(var door in doors)door.Control.Visible=!inRoom;
        pending.Visible=inRoom?!TavernRoomLoaded:!ArtLoaded;
        pending.Text=inRoom?"酒館底圖尚未裝入":PortId=="tayouan"?"大員水彩底圖尚未裝入":"月港水彩底圖尚未裝入";
        title.Text=inRoom?(PortId=="tayouan"?"大員　／　港邊酒館":"月港　／　望潮酒館"):PortId=="tayouan"?"大員　／　港邊":"月港　／　漲潮埠";
    }

    public void Present(bool confirmedArrival)=>Present("yuegang",confirmedArrival);
    public void Present(string port,bool confirmedArrival)
    {
        if(!Supports(port))return;
        ConfigurePort(port);
        Show();
        arrival?.Kill();
        string name=PortId=="tayouan"?"大員":"月港";
        landingBadge.Text=confirmedArrival?$"纜繩繫妥　／　{name}":$"已泊{name}";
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
        AddChild(button);
        doors.Add((button,new Vector2(x,y)));
    }

    void PlaceDoors()
    {
        // Follow the landmarks in the center-cropped original image when the drawer opens or the window expands.
        if(Size.X<1||Size.Y<1)return;
        float scale=Math.Max(Size.X/sourceSize.X,Size.Y/sourceSize.Y);
        var drawn=sourceSize*scale;
        var start=(Size-drawn)*.5f;
        foreach(var entry in doors)
        {
            Vector2 hit=start+entry.Point*drawn;
            entry.Control.Size=new Vector2(130,42);
            entry.Control.Position=new Vector2(
                Math.Clamp(hit.X-65,8,Math.Max(8,Size.X-138)),
                Math.Clamp(hit.Y,58,Math.Max(58,Size.Y-60)));
        }
    }

    static Button Door(string id,string title,Action action,bool back=false)
    {
        var b=new Button{Name=id,Text=title,MouseDefaultCursorShape=CursorShape.PointingHand};
        if(!back)b.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        b.AddThemeFontSizeOverride("font_size",back?16:19);
        b.AddThemeColorOverride("font_color",Paper);
        b.AddThemeColorOverride("font_hover_color",Colors.White);
        b.AddThemeColorOverride("font_pressed_color",Colors.White);
        b.AddThemeStyleboxOverride("normal",Box(new Color(back?"#72533d":"#233e35"),new Color("#d4b382"),14,10));
        b.AddThemeStyleboxOverride("hover",Box(new Color("#375648"),Gold,14,10));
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
