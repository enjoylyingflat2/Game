using Godot;

namespace Voyage.Presentation;

/// <summary>Original two-ink harbor silhouettes, not a rendering of the undecided art samples.</summary>
public partial class QuaySilhouette : Control
{
    public string Port="";
    Color Sky=new("#e4ceb0"), Dusk=new("#bf7859"), Hull=new("#32494a"),Water=new("#597c78");
    void Poly(Color c,params Vector2[] pts)=>DrawColoredPolygon(pts,c);
    public override void _Draw()
    {
        float w=Size.X,h=Size.Y,y=h*.69f;
        DrawRect(new Rect2(0,0,w,h),Sky);DrawCircle(new(w*.78f,h*.29f),h*.15f,Dusk);
        Poly(new Color("#bdae92"),new(0,y),new(0,y-10),new(w*.25f,y-25),new(w*.4f,y-8),new(w*.62f,y-20),new(w,y-3),new(w,y));
        DrawRect(new Rect2(0,y,w,h-y),Water);
        for(int i=0;i<8;i++){float u=(i*47)%System.Math.Max(w-24,1);DrawLine(new(u,y+6+i%3*5),new(u+15,y+6+i%3*5),Sky);}
        int accent=Port switch{"yuegang"=>0,"tayouan"=>1,"macau"=>2,"nagasaki"=>3,"manila"=>4,"hoian"=>5,_=>6};
        if(accent==6){Boat(w*.4f,y,1);Boat(w*.64f,y+6,.6f);return;}
        for(int i=0;i<4;i++)
        {
            float x=7+i*28,top=y-10-(accent+i)%3*3;
            DrawRect(new Rect2(x,top,23,y-top),Hull);
            if(accent is 0 or 3 or 5)Poly(Hull,new(x-5,top),new(x+5,top-3),new(x+10,top-10),new(x+21,top-4),new(x+26,top));
            else if(accent is 2 or 4)Poly(Hull,new(x-2,top),new(x+11,top-12),new(x+26,top));
            else{for(int j=0;j<3;j++)DrawRect(new Rect2(x+j*8,top-3,4,3),Hull);}
            DrawRect(new Rect2(x+9,top+4,4,6),Sky);
        }
        Boat(w*.62f,y+3,1);Boat(w*.86f,y+8,.58f);
    }
    void Boat(float x,float y,float k)
    {
        Vector2 A(float a,float b)=>new(x+a*k,y+b*k);
        Poly(Hull,A(-19,-3),A(20,-4),A(12,3),A(-10,3));DrawLine(A(0,-34),A(0,0),Hull,2);
        Poly(Dusk,A(2,-32),A(12,-24),A(16,-7),A(2,-8));Poly(Hull,A(-2,-26),A(-11,-10),A(-2,-9));
        for(int i=0;i<3;i++)DrawLine(A(2,-11-i*6),A(14-i*1.7f,-10-i*6),Hull);
    }
}
