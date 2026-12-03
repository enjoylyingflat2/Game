using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

/// <summary>An original pilot chart. Positions, wakes and compass headings follow the simulation.</summary>
public partial class SeaAtlas : Control
{
    public FreeVoyage Game=null!;
    public Action<string> SelectPort=null!;
    public FreeShip[] Ships=[];
    public FreePoint[] Course=[];
    public string Selected="";
    string hovered="";
    readonly Dictionary<string,Button> pins=new();
    static readonly Color Sea=new("#173e4b"),Grid=new("#30545b"),Land=new("#b5ad8b"),Shore=new("#e3d0a3"),
        Gold=new("#ffd28a"),Coral=new("#f88b71"),Jade=new("#a2cfbb"),Paper=new("#e7e0c4");
    // Hand-drafted, intentionally simplified coastline; lon,lat pairs.
    static readonly float[][] Coasts=[
        [100,38,121.8f,38,121,36.8f,119.6f,35,121.9f,31.6f,121.4f,30.7f,120.9f,30.4f,121.9f,29.9f,121.1f,28.2f,120.6f,27.4f,119.7f,26.3f,119.4f,25.6f,118.6f,25,117.8f,24.3f,116.5f,23.1f,115.1f,22.7f,114.2f,22.5f,113.5f,22.1f,112,21.7f,110.6f,21.2f,110.1f,20.3f,109.8f,21.4f,108,21.5f,107,20.8f,106.5f,19.9f,105.8f,19.2f,106.5f,17.7f,108.2f,16.1f,108.4f,15.5f,109.2f,13.4f,109.3f,12,108.4f,11,106.6f,10.3f,105,9,100,9],
        [110.1f,20.1f,111,19.7f,110.5f,18.7f,109.4f,18.2f,108.7f,18.6f,108.8f,19.5f],
        [121.55f,25.3f,122,25,121.7f,24.2f,121.3f,23.1f,120.85f,21.9f,120.3f,22.5f,120.08f,23.1f,120.3f,24,120.7f,24.7f],
        [120.6f,18.6f,121.1f,18.4f,122.15f,18.5f,122.4f,17.1f,121.6f,15.6f,121.9f,14.2f,122.7f,13.9f,123.7f,13.9f,124.1f,13.1f,123,13.5f,122.3f,13.4f,121.5f,13.9f,120.7f,13.8f,120.5f,14.4f,120.9f,14.6f,120.2f,14.7f,119.9f,16.1f,120.4f,17.1f],
        [120.4f,13.5f,121,13.4f,121.5f,12.4f,121.1f,12.2f,120.5f,12.7f],
        [129.5f,33.2f,130.2f,33.9f,130.9f,33.8f,131.7f,33.6f,131.9f,32.9f,131.4f,31.5f,130.7f,31.1f,130.4f,31.7f,130.6f,32.6f,130.2f,32.9f,129.9f,32.6f],
        [131,34.1f,132.2f,34.4f,133.4f,34.4f,135.9f,35.4f,136,38,133.5f,36.3f,132.5f,35.5f,131.4f,34.9f],
        [126,38,130,38,129.4f,35.7f,129.1f,35.1f,128.5f,34.9f,127.5f,34.7f,126.4f,34.3f,126.1f,35.2f]
    ];
    Vector2 P(double lat,double lon)=>new((float)((lon-104.3)/29.1)*Size.X,(float)((35.6-lat)/24.1)*(Size.Y-100)+27);
    public override void _Ready()
    {
        ClipContents=true;CustomMinimumSize=new Vector2(400,340);
        foreach(var p in Game.Ports)
        {
            var b=new Button{Name="Port_"+p.Id,Text="◉ "+p.Name,MouseDefaultCursorShape=CursorShape.PointingHand};
            var box=new StyleBoxFlat{BgColor=new Color("#193943"),BorderColor=new Color("#bfab7c"),BorderWidthBottom=1,ContentMarginLeft=4,ContentMarginRight=4};
            b.AddThemeStyleboxOverride("normal",box);b.AddThemeFontSizeOverride("font_size",15);b.AddThemeColorOverride("font_color",Paper);AddChild(b);pins[p.Id]=b;
            string id=p.Id;b.Pressed+=()=>SelectPort(id);
            b.MouseEntered+=()=>{hovered=id;QueueRedraw();};
            b.MouseExited+=()=>{if(hovered==id)hovered="";QueueRedraw();};
        }
        Resized+=PositionPorts;PositionPorts();
    }
    void PositionPorts()
    {
        foreach(var p in Game.Ports)
        {
            var b=pins[p.Id];Vector2 loc=P(p.Lat,p.Lon);
            b.Position=loc+(p.Id is "yuegang" or "macau"?new Vector2(-b.GetCombinedMinimumSize().X-7,-19):new Vector2(8,0));
        }
        QueueRedraw();
    }
    void Type(Vector2 pos,string text,int size,Color c)=>DrawString(GetThemeDefaultFont(),pos,text,HorizontalAlignment.Left,-1,size,c);
    public override void _Draw()
    {
        if(Game==null)return;
        DrawRect(new Rect2(Vector2.Zero,Size),Sea);
        for(int lon=105;lon<=135;lon+=5){var x=P(0,lon).X;DrawLine(new(x,0),new(x,Size.Y-60),Grid);}
        for(int lat=10;lat<=35;lat+=5){var y=P(lat,110).Y;DrawLine(new(0,y),new(Size.X,y),Grid);}
        foreach(var line in Coasts)
        {
            var pts=new Vector2[line.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=P(line[2*i+1],line[2*i]);
            DrawColoredPolygon(pts,Land);for(int i=0;i<pts.Length;i++)DrawLine(pts[i],pts[(i+1)%pts.Length],Shore,1.8f,true);
        }
        foreach(var lane in Game.Lanes)
        {
            bool active=lane.From==Selected||lane.To==Selected;
            for(int i=1;i<lane.Points.Length;i++){var a=lane.Points[i-1];var b=lane.Points[i];DrawDashedLine(P(a.Lat,a.Lon),P(b.Lat,b.Lon),active?new Color("#bea378"):new Color("#6e8a83"),1.5f,5);}
        }
        for(int i=1;i<Course.Length;i++){var a=Course[i-1];var b=Course[i];DrawLine(P(a.Lat,a.Lon),P(b.Lat,b.Lon),Gold,2.8f,true);}
        Type(P(26.9,109),"閩　海",23,new Color("#555b4e"));Type(P(24.6,125.5),"東　海",19,new Color("#7c9c9a"));
        Type(P(13.9,110.8),"南　海",22,new Color("#7c9c9a"));
        foreach(var p in Game.Ports){var v=P(p.Lat,p.Lon);DrawCircle(v,3,Paper);if(p.Id==Selected)DrawArc(v,8,0,Mathf.Tau,24,Gold,2,true);}
        foreach(var ship in Ships.OrderBy(x=>x.Player))
        {
            var pos=P(ship.Lat,ship.Lon);
            if(ship.Port.Length>0){int k=Array.IndexOf(Ships,ship);pos+=new Vector2(5+(k%4)*6,9+(k/4)*7);}
            double h=ship.HeadingDegrees;var f=new Vector2((float)Math.Sin(h*Math.PI/180),-(float)Math.Cos(h*Math.PI/180));var side=new Vector2(-f.Y,f.X);
            var color=ship.Player?Gold:ship.Id.StartsWith("coast",StringComparison.Ordinal)?Jade:Coral;
            float ksize=ship.Player?1.2f:.83f;
            DrawColoredPolygon([pos+f*9*ksize,pos-f*5*ksize+side*4*ksize,pos-f*3*ksize,pos-f*5*ksize-side*4*ksize],color);
            if(ship.Port==""){DrawLine(pos-f*6+side*2,pos-f*14+side*5,new Color(color,.6f),1.2f,true);DrawLine(pos-f*6-side*2,pos-f*14-side*5,new Color(color,.6f),1.2f,true);}
            if(ship.Player)DrawArc(pos,12,0,Mathf.Tau,24,Gold,1,true);
        }
        var baseY=Size.Y-57;DrawRect(new Rect2(0,baseY,Size.X,60),new Color("#142f39"));
        Type(new(12,baseY+23),"▲ 自船",15,Gold);Type(new(89,baseY+23),"▲ 競商",15,Coral);Type(new(164,baseY+23),"▲ 沿岸船",15,Jade);
        var hover=Game.Ports.FirstOrDefault(p=>p.Id==hovered);
        Type(new(12,baseY+46),hover!=null?$"{hover.Name}    在地貨：{hover.Specialty}":"點港名選港　／　金線：現行航向　／　虛線：商路　／　北向上",14,Paper);
    }
}
