using System;
using Godot;

namespace Voyage.Presentation;

/// <summary>An illustrative chart, deliberately not a second navigation system.</summary>
public partial class VoyageChart : Control
{
    static readonly Color Sea = new("#7ba3a3"), Pale = new("#f0e4c5"), SeaLine = new("#26483b30"),
        Coast = new("#e3d0a3"), Land = new("#beb894"), FarRoute=new("#5b503a"),
        Red = new("#98452e"), Gold = new("#f6ce84"), Ink = new("#213b31"), Fog = new("#376158");
    Texture2D? water,land,harbor,player,coastal;
    static Texture2D? LoadArt(string id)
    {
        string path="res://Art/SeaChart/"+id;
        return ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
    }
    string _stage = "title", _destination = "";
    public void ShowRoute(string stage,string destination)
    {
        _stage=stage;_destination=destination;QueueRedraw();
    }
    public override void _Ready()
    {
        water=LoadArt("water.webp");land=LoadArt("land.webp");
        harbor=LoadArt("port-landmark.png");player=LoadArt("ship-player.png");coastal=LoadArt("ship-coastal.png");
        TextureRepeat=TextureRepeatEnum.Enabled;
        SetMeta("watercolor_ready",water!=null&&land!=null&&harbor!=null&&player!=null&&coastal!=null);
        Resized+=QueueRedraw;
    }
    static Vector2 P(float x,float y)=>new(x,y);

    public override void _Draw()
    {
        if(Size.X<=0||Size.Y<=0)return;
        var font=GetThemeDefaultFont();
        Vector2 V(float x,float y)=>new(x*Size.X,y*Size.Y);
        void Poly(Color color,params Vector2[] ps)
        {
            for(int i=0;i<ps.Length;i++)ps[i]=V(ps[i].X,ps[i].Y);
            if(land==null)DrawColoredPolygon(ps,color);
            else
            {
                var uv=new Vector2[ps.Length];
                for(int i=0;i<ps.Length;i++)uv[i]=ps[i]/390f;
                DrawColoredPolygon(ps,Colors.White,uv,land);
            }
        }
        void Path(Color color,float width,params Vector2[] ps)
        {
            for(int i=0;i<ps.Length;i++)ps[i]=V(ps[i].X,ps[i].Y);
            DrawPolyline(ps,color,width,true);
        }
        void Words(float x,float y,string text,int sz,Color color)
            =>DrawString(font,V(x,y),text,HorizontalAlignment.Left,-1,sz,color);
        void Dashes(Vector2 from,Vector2 to,Color c)
        {
            Vector2 a=V(from.X,from.Y),b=V(to.X,to.Y);
            float length=a.DistanceTo(b);
            if(length<1)return;
            for(float d=0;d<length;d+=13)
                DrawLine(a.Lerp(b,d/length),a.Lerp(b,Mathf.Min(length,d+7)/length),c,2,true);
        }

        void Icon(Texture2D? texture,Vector2 center,float edge)
        {
            if(texture!=null)
            {
                var size=new Vector2(edge,edge);
                DrawTextureRect(texture,new Rect2(center-size*.5f,size),false);
            }
        }

        DrawRect(new Rect2(Vector2.Zero,Size),Sea);
        if(water!=null)DrawTextureRect(water,new Rect2(Vector2.Zero,Size),true);
        for(int i=1;i<12;i++)
        {
            DrawLine(V(i/12f,0),V(i/12f,1),SeaLine,1);
            DrawLine(V(0,i/12f),V(1,i/12f),SeaLine,1);
        }
        // Hand-drawn polygons, not imported geography.
        Poly(Land,P(0,0),P(.58f,0),P(.54f,.10f),P(.47f,.12f),P(.42f,.21f),P(.31f,.20f),P(.27f,.30f),
            P(.20f,.29f),P(.16f,.40f),P(.08f,.43f),P(.06f,.52f),P(0,.56f));
        Path(Coast,2,P(.58f,0),P(.54f,.10f),P(.47f,.12f),P(.42f,.21f),P(.31f,.20f),P(.27f,.30f),
            P(.20f,.29f),P(.16f,.40f),P(.08f,.43f),P(.06f,.52f),P(0,.56f));
        Poly(Land,P(.62f,.22f),P(.66f,.24f),P(.674f,.29f),P(.655f,.37f),P(.60f,.43f),P(.57f,.405f),
            P(.58f,.33f),P(.608f,.28f));
        Path(Coast,2,P(.62f,.22f),P(.66f,.24f),P(.674f,.29f),P(.655f,.37f),P(.60f,.43f),P(.57f,.405f),
            P(.58f,.33f),P(.608f,.28f),P(.62f,.22f));
        Poly(Land,P(.83f,.63f),P(.89f,.66f),P(.90f,.72f),P(.93f,.76f),P(.92f,.84f),P(.88f,.86f),
            P(.858f,.81f),P(.79f,.76f),P(.81f,.72f));
        Path(Coast,2,P(.83f,.63f),P(.89f,.66f),P(.90f,.72f),P(.93f,.76f),P(.92f,.84f),P(.88f,.86f),
            P(.858f,.81f),P(.79f,.76f),P(.81f,.72f),P(.83f,.63f));
        Poly(Land,P(.95f,.855f),P(.985f,.87f),P(1,.92f),P(.962f,.91f));
        Words(.06f,.13f,"東海與南洋",20,Ink);

        var yue=P(.29f,.315f);var bend=P(.49f,.47f);var sea=P(.63f,.56f);
        var tay=P(.566f,.395f);var man=P(.788f,.751f);
        bool atChoice=_stage is "encounter" or "reroute", arrived=_stage is "arrival" or "settlement";
        Color nearColor=(atChoice||arrived&&_destination=="tayouan")?Red:Fog;
        Color farColor=arrived&&_destination=="tayouan"?Fog:Gold;
        Path(FarRoute,4.3f,yue,bend,sea,man);
        Path(farColor,2.25f,yue,bend,sea,man);
        if(arrived&&_destination=="tayouan") Path(Gold,2.5f,yue,bend,sea);
        if(arrived&&_destination=="tayouan") Path(Red,2.5f,sea,P(.576f,.509f),tay);
        else
        {
            Dashes(sea,P(.576f,.509f),nearColor);
            Dashes(P(.576f,.509f),tay,nearColor);
        }

        void Port(Vector2 n,string name,float dx,float dy,Color c)
        {
            var p=V(n.X,n.Y);
            DrawCircle(p,6,Ink,true,-1,true);
            DrawCircle(p,3,c,true,-1,true);
            Icon(harbor,p+new Vector2(0,-13),36);
            var origin=V(n.X+dx,n.Y+dy);
            float width=font.GetStringSize(name,HorizontalAlignment.Left,-1,17).X+14;
            DrawRect(new Rect2(origin-new Vector2(7,20),new Vector2(width,28)),new Color(.13f,.26f,.22f,.92f));
            Words(n.X+dx,n.Y+dy,name,17,Pale);
        }
        Port(yue,"月港",-.11f,.053f,Gold);Port(tay,"大員",.115f,-.009f,nearColor);Port(man,"馬尼拉",-.15f,.075f,Gold);
        Vector2 boat=arrived?(_destination=="tayouan"?tay:man):atChoice?sea:
            _stage=="departure"?yue.Lerp(bend,.65f):yue;
        var boatAt=V(boat.X,boat.Y);
        Icon(player,boatAt+new Vector2(12,-3),50);
        if(atChoice)
        {
            var at=V(sea.X,sea.Y);
            DrawArc(at,19,0,Mathf.Tau,28,Red,2.3f,true);
            Icon(coastal,at+new Vector2(34,-18),39);
            Words(.71f,.53f,"遇信船",16,Ink);
        }

        var rose=V(.20f,.675f);
        DrawArc(rose,35,0,Mathf.Tau,36,Fog,1,true);
        DrawArc(rose,26,0,Mathf.Tau,36,Fog,1,true);
        DrawLine(rose+new Vector2(-26,0),rose+new Vector2(26,0),Fog,1,true);
        DrawColoredPolygon([rose+new Vector2(0,-30),rose+new Vector2(7,0),rose,rose+new Vector2(-7,0)],Gold);
        DrawColoredPolygon([rose+new Vector2(0,30),rose+new Vector2(7,0),rose,rose+new Vector2(-7,0)],Coast);
        DrawString(font,rose+new Vector2(-6,-41),"北",HorizontalAlignment.Left,-1,13,Ink);
        DrawRect(new Rect2(V(0,.90f),new Vector2(Size.X,Size.Y*.10f)),new Color(.13f,.26f,.22f,.9f));
        DrawLine(V(0,.90f),V(1,.90f),Coast,1,true);
        Words(.06f,.957f,"教學航線示意",14,Pale);
        Words(.70f,.957f,"近岸  ／  南洋",14,Pale);
        DrawRect(new Rect2(Vector2.Zero,Size),Coast,false,2);
    }
}
