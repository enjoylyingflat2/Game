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
    public Action<string>? ShipInspected;
    FreeShip[] ships=[];
    readonly Dictionary<string,Button> shipButtons=new();
    string inspected="",mouseShip="",keyShip="";
    public string InspectedShip=>inspected;
    public FreeShip[] Ships
    {
        get=>ships;
        set{ships=value;if(IsNodeReady())SyncShipButtons();}
    }
    public FreePoint[] Course=[];
    public string Selected="";
    string hovered="";
    readonly Dictionary<string,Button> pins=new();
    static readonly Color Sea=new("#173e4b"),Grid=new("#31574c38"),Land=new("#b5ad8b"),Shore=new("#e3d0a3"),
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
    Texture2D? waterArt,landArt,playerArt,rivalArt,coastalArt,portArt;
    readonly Dictionary<string,AtlasTexture> landmarkSprites=new(StringComparer.Ordinal);
    readonly Dictionary<string,Texture2D?> surveyArt=new(StringComparer.Ordinal);
    public bool ArtLoaded=>waterArt!=null&&landArt!=null&&playerArt!=null&&rivalArt!=null&&coastalArt!=null&&portArt!=null;
    static Texture2D? Art(string name)
    {
        string path="res://Art/SeaChart/"+name;
        return ResourceLoader.Exists(path)?ResourceLoader.Load<Texture2D>(path):null;
    }
    void Icon(Texture2D? art,Vector2 p,float size,bool flip=false)
    {
        if(art==null)return;
        if(flip)DrawSetTransform(p,0,new Vector2(-1,1));
        DrawTextureRect(art,new Rect2((flip?Vector2.Zero:p)-new Vector2(size,size)*.5f,new Vector2(size,size)),false);
        if(flip)DrawSetTransform(Vector2.Zero);
    }
    Vector2 P(double lat,double lon)=>new((float)((lon-104.3)/29.1)*Size.X,(float)((35.6-lat)/24.1)*(Size.Y-100)+27);
    public override void _Ready()
    {
        waterArt=Art("water.webp");landArt=Art("land.webp");playerArt=Art("ship-player.png");
        rivalArt=Art("ship-rival.png");coastalArt=Art("ship-coastal.png");portArt=Art("port-landmark.png");
        if(Art("ports-b.png") is {} atlas&&atlas.GetWidth()==384&&atlas.GetHeight()==256)
        {
            string[] portOrder=["yuegang","tayouan","nagasaki","macau","manila","hoian"];
            for(int i=0;i<portOrder.Length;i++)
                landmarkSprites[portOrder[i]]=new AtlasTexture{
                    Atlas=atlas,Region=new Rect2(i%3*128,i/3*128,128,128),FilterClip=true};
        }
        SetMeta("watercolor_landmarks",landmarkSprites.Count);
        TextureRepeat=TextureRepeatEnum.Enabled;
        ClipContents=true;CustomMinimumSize=new Vector2(400,340);
        foreach(var p in Game.Ports)
        {
            var b=new Button{Name="Port_"+p.Id,Text=p.Name,MouseDefaultCursorShape=CursorShape.PointingHand};
            var box=new StyleBoxFlat{BgColor=new Color("#29483b"),BorderColor=new Color("#bfab7c"),BorderWidthBottom=1,ContentMarginLeft=4,ContentMarginRight=4};
            b.AddThemeStyleboxOverride("normal",box);b.AddThemeFontSizeOverride("font_size",15);b.AddThemeColorOverride("font_color",Paper);AddChild(b);pins[p.Id]=b;
            WatercolorButton.Apply(b,true,5,2);
            string id=p.Id;b.Pressed+=()=>SelectPort(id);
            b.MouseEntered+=()=>{hovered=id;QueueRedraw();};
            b.MouseExited+=()=>{if(hovered==id)hovered="";QueueRedraw();};
        }
        Resized+=PositionPorts;PositionPorts();
    }
    Vector2 Centre(FreeShip ship)
    {
        var pos=P(ship.Lat,ship.Lon);
        if(ship.Port.Length>0){int k=Array.IndexOf(ships,ship);pos+=new Vector2(5+(k%4)*6,9+(k/4)*7);}
        return pos;
    }
    void SyncShipButtons()
    {
        bool added=false;
        foreach(var ship in ships.OrderBy(s=>s.Player))
        {
            string id=ship.Id;
            if(!shipButtons.TryGetValue(id,out var button))
            {
                button=new Button{Name="Ship_"+id,MouseDefaultCursorShape=CursorShape.PointingHand};
                var empty=new StyleBoxEmpty();
                foreach(var style in new[]{"normal","hover","pressed","focus","disabled"})button.AddThemeStyleboxOverride(style,empty);
                button.Pressed+=()=>{inspected=inspected==id?"":id;ShipInspected?.Invoke(inspected);QueueRedraw();};
                button.MouseEntered+=()=>{mouseShip=id;QueueRedraw();};
                button.MouseExited+=()=>{if(mouseShip==id)mouseShip="";QueueRedraw();};
                button.FocusEntered+=()=>{keyShip=id;QueueRedraw();};
                button.FocusExited+=()=>{if(keyShip==id)keyShip="";QueueRedraw();};
                AddChild(button);shipButtons.Add(id,button);added=true;
            }
            float hit=ship.Player?34:27;
            button.Size=new Vector2(hit,hit);
            button.Position=Centre(ship)-button.Size*.5f;
            button.Show();
        }
        foreach(var pair in shipButtons)
            if(!ships.Any(ship=>ship.Id==pair.Key))pair.Value.Hide();
        if(added)foreach(var pin in pins.Values)MoveChild(pin,GetChildCount()-1);
    }
    string Describe(FreeShip ship)
    {
        var kind=ship.Player?"本船":ship.Id.StartsWith("coast",StringComparison.Ordinal)?"沿岸船":"競商";
        string[] winds=["北","東北","東","東南","南","西南","西","西北"];
        var state=ship.Port.Length>0?"泊於 "+Game.PortName(ship.Port):
            "向"+winds[((int)Math.Round(ship.HeadingDegrees/45)+8)%8]+"航行";
        if(ship.Player&&ship.Destination.Length>0)state+=" · 前往 "+Game.PortName(ship.Destination);
        return $"{ship.Name} · {kind} · {state}";
    }
    void PositionPorts()
    {
        foreach(var p in Game.Ports)
        {
            var b=pins[p.Id];Vector2 loc=P(p.Lat,p.Lon);
            b.Position=loc+(p.Id is "yuegang" or "macau"?new Vector2(-b.GetCombinedMinimumSize().X-7,-19):new Vector2(8,0));
        }
        SyncShipButtons();
        QueueRedraw();
    }
    void Type(Vector2 pos,string text,int size,Color c)=>DrawString(GetThemeDefaultFont(),pos,text,HorizontalAlignment.Left,-1,size,c);
    public override void _Draw()
    {
        if(Game==null)return;
        DrawRect(new Rect2(Vector2.Zero,Size),Sea);
        if(waterArt!=null)
        {
            DrawTextureRect(waterArt,new Rect2(Vector2.Zero,Size),true);
            DrawRect(new Rect2(Vector2.Zero,Size),new Color("#173f3a38"));
        }
        for(int lon=105;lon<=135;lon+=5){var x=P(0,lon).X;DrawLine(new(x,0),new(x,Size.Y-60),Grid);}
        for(int lat=10;lat<=35;lat+=5){var y=P(lat,110).Y;DrawLine(new(0,y),new(Size.X,y),Grid);}
        foreach(var line in Coasts)
        {
            var pts=new Vector2[line.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=P(line[2*i+1],line[2*i]);
            if(landArt!=null)
                // One unique location on the painting for each geographic point, even on resize.
                // Work in the full coastline bounds; no vertex ever wraps at a texture edge.
                DrawColoredPolygon(pts,Colors.White,Enumerable.Range(0,pts.Length)
                    .Select(i=>new Vector2(.015f+.97f*(line[2*i]-100f)/36f,
                        .015f+.97f*(38f-line[2*i+1])/29f)).ToArray(),landArt);
            else DrawColoredPolygon(pts,Land);
            for(int i=0;i<pts.Length;i++)DrawLine(pts[i],pts[(i+1)%pts.Length],Shore,1.8f,true);
        }
        foreach(var lane in Game.Lanes)
        {
            bool active=lane.From==Selected||lane.To==Selected;
            for(int i=1;i<lane.Points.Length;i++){var a=lane.Points[i-1];var b=lane.Points[i];DrawDashedLine(P(a.Lat,a.Lon),P(b.Lat,b.Lon),active?new Color("#bea378"):new Color("#6e8a83"),1.5f,5);}
        }
        for(int i=1;i<Course.Length;i++)
        {
            var a=Course[i-1];var b=Course[i];
            var from=P(a.Lat,a.Lon);var to=P(b.Lat,b.Lon);
            DrawLine(from,to,new Color("#305047"),5.2f,true);
            DrawLine(from,to,Gold,2.8f,true);
        }
        Type(P(26.9,109),"閩　海",16,new Color("#555b4e"));Type(P(24.6,125.5),"東　海",14,new Color("#456b61"));
        Type(P(13.9,110.8),"南　海",15,new Color("#456b61"));
        foreach(var p in Game.Ports)
        {
            var v=P(p.Lat,p.Lon);
            if(landmarkSprites.TryGetValue(p.Id,out var mark))
                Icon(mark,v+new Vector2(0,-20),p.Id=="yuegang"?49:45);
            else if(portArt!=null)Icon(portArt,v+new Vector2(0,-9),26);
            else DrawCircle(v,3,Paper);
            int hall=Game.OwnHallLevel(p.Id);
            if(hall>0)
            {
                var signal=v+new Vector2(17,-27);
                DrawCircle(signal,8,new Color("#804732"),true,-1,true);
                DrawArc(signal,8,0,Mathf.Tau,20,new Color("#e9d3a7"),1,true);
                Type(signal+new Vector2(-3.5f,4),hall.ToString(System.Globalization.CultureInfo.InvariantCulture),11,Paper);
            }
            if(p.Id==Selected)DrawArc(v,8,0,Mathf.Tau,24,Gold,2,true);
        }
        foreach(var surveyed in Game.Surveyed)
        {
            var mark=surveyed.Spot;
            if(!surveyArt.TryGetValue(mark.Id,out var texture))
            {
                string path="res://Art/Survey/"+mark.Id+"-b.webp";
                surveyArt[mark.Id]=texture=ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
            }
            Vector2 at=P(mark.Lat,mark.Lon);
            var slip=at+(mark.Id=="white-reef"?new Vector2(-44,53):new Vector2(12,-36));
            DrawLine(at+(slip-at).Normalized()*8,slip,new Color("#5e8270"),1.2f,true);
            if(texture!=null)Icon(texture,slip,24);
            Type(slip+new Vector2(15,5),mark.Name,13,new Color("#193d35"));
        }
        foreach(var ship in Ships.OrderBy(x=>x.Player))
        {
            var pos=Centre(ship);
            double h=ship.HeadingDegrees;var f=new Vector2((float)Math.Sin(h*Math.PI/180),-(float)Math.Cos(h*Math.PI/180));var side=new Vector2(-f.Y,f.X);
            var color=ship.Player?Gold:ship.Id.StartsWith("coast",StringComparison.Ordinal)?Jade:Coral;
            var art=ship.Player?playerArt:ship.Id.StartsWith("coast",StringComparison.Ordinal)?coastalArt:rivalArt;
            if(ship.Id==inspected||ship.Id==mouseShip||ship.Id==keyShip)DrawArc(pos,ship.Player?20:17,0,Mathf.Tau,32,color,1.2f,true);
            if(ship.Player)DrawArc(pos,20,0,Mathf.Tau,32,Gold,1.25f,true);
            if(art!=null)Icon(art,pos,ship.Player?48:38,ship.Port==""&&f.X<-.12f);
            else DrawCircle(pos,ship.Player?5:3,color);
            if(ship.Port=="")DrawLine(pos+f*13,pos+f*19,color,1.6f,true);
            if(ship.Port==""){DrawLine(pos-f*6+side*2,pos-f*14+side*5,new Color(color,.6f),1.2f,true);DrawLine(pos-f*6-side*2,pos-f*14-side*5,new Color(color,.6f),1.2f,true);}
        }
        var baseY=Size.Y-57;DrawRect(new Rect2(0,baseY,Size.X,60),new Color("#233e35"));
        Icon(playerArt,new(22,baseY+18),25);Type(new(36,baseY+23),"自船",14,Gold);
        Icon(rivalArt,new(89,baseY+18),25);Type(new(104,baseY+23),"競商",14,Coral);
        Icon(coastalArt,new(160,baseY+18),25);Type(new(175,baseY+23),"沿岸船",14,Jade);
        var hover=Game.Ports.FirstOrDefault(p=>p.Id==hovered);
        string look=mouseShip!=""?mouseShip:inspected!=""?inspected:keyShip;
        var observed=ships.FirstOrDefault(ship=>ship.Id==look);
        int own=hover!=null?Game.OwnHallLevel(hover.Id):0;
        Type(new(12,baseY+46),hover!=null?$"{hover.Name}　在地貨：{hover.Specialty}"+(own>0?$"　商館 {own} 級":""):observed!=null?Describe(observed):"點船察看　／　點港定航　／　黃線：本船航向",14,Paper);
    }
}
