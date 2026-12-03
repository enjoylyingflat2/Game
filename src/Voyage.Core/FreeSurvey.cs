namespace Voyage.Core;

// These fictional chart marks lie on actual passages, not a separate transport system.
public sealed record FreeSurveySpot(string Id,string Name,string Story,double Lat,double Lon);
public sealed record FreeSurveyMark(FreeSurveySpot Spot,int Day);

public sealed partial class FreeVoyage
{
    private sealed record SurveyPlace(string Id,string A,string B,string Name,string Story,double Center,double Radius);
    private static readonly SurveyPlace[] SurveyPlaces=[
        new("white-reef","tayouan","yuegang","白潮礁","礁頂有半圈漆退的紅。它不像神蹟，倒像有人每一季都回來補一筆。",.50,.27),
        new("swallow-water","manila","tayouan","燕回水","一抹飛影從浪間抬起。連著飛回去的方向，留在空白海圖上吧。",.54,.14),
        new("two-hills","nagasaki","tayouan","雙岬霧門","海霧移開時，兩邊的黑岬像沒闔緊的門。畫完，遠處已不見。",.48,.13)
    ];
    private readonly List<FreeSurveyMark> surveyed=new();
    private IReadOnlyList<FreeSurveyMark>? surveyView;
    public IReadOnlyList<FreeSurveyMark> Surveyed=>surveyView??=surveyed.AsReadOnly();

    public FreeSurveySpot? VisibleSurvey
    {
        get
        {
            if(!AtSea||TideChoice!=null)return null;
            var ship=world.State.Ships[Player];
            if(ship.Supplies<=ship.Remaining)return null;
            var edge=ship.Path[0];
            var along=(edge.Start+(edge.End-edge.Start)*(double)ship.LegDay/edge.Days)/1_000_000d;
            var hit=SurveyPlaces.FirstOrDefault(x=>x.A==edge.A&&x.B==edge.B&&Math.Abs(along-x.Center)<=x.Radius&&
                !surveyed.Any(mark=>mark.Spot.Id==x.Id));
            if(hit==null)return null;
            var (anchor,_)=geometry[(edge.A,edge.B)].At(hit.Center,true);
            return new(hit.Id,hit.Name,hit.Story,anchor.Lat,anchor.Lon);
        }
    }

    public bool SurveyWhileAfloat(string id)
    {
        if(VisibleSurvey is not {} spot||spot.Id!=id)return false;
        RememberDockStep("survey-watch",id);
        AdvanceOneDay(true);
        surveyed.Add(new(spot,world.Day));
        if(LastEncounter?.NeedsDecision!=true)
            Note("survey-watch",$"船就地停看一天，糧去一日。{spot.Name}已記到海圖。");
        return true;
    }

    private static bool ValidSurveyId(string id)=>SurveyPlaces.Any(x=>x.Id==id);
}
