using System;
using Godot;

namespace Voyage.Presentation;

/// <summary>An illustrative chart, deliberately not a second navigation system.</summary>
public partial class VoyageChart : Control
{
    static readonly Color Sea = new("#0f303c"), Pale = new("#efdcb6"), SeaLine = new("#294651"),
        Coast = new("#bb956b"), Land = new("#765741"), LandLine = new("#936c4c"),
        Red = new("#ff967b"), Gold = new("#efbc69"), Ink = new("#0f303c"), Fog = new("#b4c8c1");
    string _stage = "title", _destination = "";
    public void ShowRoute(string stage,string destination)
    {
        _stage=stage;_destination=destination;QueueRedraw();
    }
    public override void _Ready() => Resized += QueueRedraw;
    static Vector2 P(float x,float y)=>new(x,y);

    public override void _Draw()
    {
        if(Size.X<=0||Size.Y<=0)return;
        var font=GetThemeDefaultFont();
        Vector2 V(float x,float y)=>new(x*Size.X,y*Size.Y);
        void Poly(Color color,params Vector2[] ps)
        {
            for(int i=0;i<ps.Length;i++)ps[i]=V(ps[i].X,ps[i].Y);
            DrawColoredPolygon(ps,color);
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

        DrawRect(new Rect2(Vector2.Zero,Size),Sea);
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
        for(int i=0;i<8;i++)
        {
            float x=.015f+i*.037f;
            Path(LandLine,1,P(x,.11f),P(x+.075f,.057f));
            if(i<4)Path(LandLine,1,P(x,.22f),P(x+.095f,.163f));
        }
        Poly(Land,P(.62f,.22f),P(.66f,.24f),P(.674f,.29f),P(.655f,.37f),P(.60f,.43f),P(.57f,.405f),
            P(.58f,.33f),P(.608f,.28f));
        Path(Coast,2,P(.62f,.22f),P(.66f,.24f),P(.674f,.29f),P(.655f,.37f),P(.60f,.43f),P(.57f,.405f),
            P(.58f,.33f),P(.608f,.28f),P(.62f,.22f));
        Poly(Land,P(.83f,.63f),P(.89f,.66f),P(.90f,.72f),P(.93f,.76f),P(.92f,.84f),P(.88f,.86f),
            P(.858f,.81f),P(.79f,.76f),P(.81f,.72f));
        Path(Coast,2,P(.83f,.63f),P(.89f,.66f),P(.90f,.72f),P(.93f,.76f),P(.92f,.84f),P(.88f,.86f),
            P(.858f,.81f),P(.79f,.76f),P(.81f,.72f),P(.83f,.63f));
        Poly(Land,P(.95f,.855f),P(.985f,.87f),P(1,.92f),P(.962f,.91f));
        Words(.06f,.14f,"東海與南洋",19,Pale);

        var yue=P(.29f,.315f);var bend=P(.49f,.47f);var sea=P(.63f,.56f);
        var tay=P(.566f,.395f);var man=P(.788f,.751f);
        bool atChoice=_stage is "encounter" or "reroute", arrived=_stage is "arrival" or "settlement";
        Color nearColor=(atChoice||arrived&&_destination=="tayouan")?Red:Fog;
        Color farColor=arrived&&_destination=="tayouan"?SeaLine:Gold;
        Path(farColor,2.5f,yue,bend,sea,man);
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
            DrawCircle(p,8,Sea,true,-1,true);
            DrawCircle(p,5,c,true,-1,true);
            Words(n.X+dx,n.Y+dy,name,19,Pale);
        }
        Port(yue,"月港",-.11f,.053f,Gold);Port(tay,"大員",.115f,-.009f,nearColor);Port(man,"馬尼拉",-.15f,.075f,Gold);
        if(atChoice)
        {
            var at=V(sea.X,sea.Y);
            Vector2[] mark=[at+new Vector2(0,-13),at+new Vector2(13,0),at+new Vector2(0,13),at+new Vector2(-13,0)];
            DrawColoredPolygon(mark,Red);
            DrawCircle(at,3,Ink,true,-1,true);
            Words(.68f,.54f,"遇船",18,Red);
        }

        var rose=V(.20f,.675f);
        DrawArc(rose,35,0,Mathf.Tau,36,Fog,1,true);
        DrawArc(rose,26,0,Mathf.Tau,36,SeaLine,1,true);
        DrawLine(rose+new Vector2(-26,0),rose+new Vector2(26,0),Fog,1,true);
        DrawColoredPolygon([rose+new Vector2(0,-30),rose+new Vector2(7,0),rose,rose+new Vector2(-7,0)],Gold);
        DrawColoredPolygon([rose+new Vector2(0,30),rose+new Vector2(7,0),rose,rose+new Vector2(-7,0)],Coast);
        DrawString(font,rose+new Vector2(-6,-41),"北",HorizontalAlignment.Left,-1,13,Pale);
        DrawLine(V(.055f,.893f),V(.945f,.893f),Coast,1,true);
        Words(.06f,.943f,"航線示意  ·  非實際位置",14,Fog);
        Words(.70f,.943f,"近岸  ／  南洋",14,Pale);
        DrawRect(new Rect2(Vector2.Zero,Size),Coast,false,2);
    }
}
