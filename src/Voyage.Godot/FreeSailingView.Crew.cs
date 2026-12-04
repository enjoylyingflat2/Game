using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    bool askLin,linShowHigh;
    Button crewAsk=null!,crewToggleComparison=null!,crewMark=null!,crewJoin=null!;
    Label crewEstimate=null!,crewInvite=null!;
    FreeCrewRoute? crewRoute;
    string linGood="";

    void AddCrewReportControls()
    {
        crewAsk=Act(reports,"AskLin","問林淺怎麼走",()=>{askLin=!askLin;linShowHigh=false;Refresh();});
        crewEstimate=Line(reports,"",15,Gold);
        var actions=Row(reports);
        crewToggleComparison=Act(actions,"LinTogglePaper","另一張",()=>{linShowHigh=!linShowHigh;Refresh();});
        crewMark=Act(actions,"MarkLinRoute","在海圖標記",()=>{
            if(crewRoute is {} route)Select(route.Port);
        });
    }
    void AddCrewTavernControls()
    {
        crewInvite=Line(tavernPeople,"",15,Gold);
        crewJoin=Act(tavernPeople,"RecruitLin","邀林淺上船",()=>{
            if(!Game.RecruitLin())return;
            ShowEvent();Refresh();
        });
    }
    void RefreshCrew()
    {
        bool onDuty=Game.LinAboard;
        crewJoin.Visible=Game.LinCanBoard;
        bool hint=Game.CourierLetter?.Phase=="returned";
        crewInvite.Text=Game.LinCanBoard?"林淺：「我能跟船。紙上價格，不是現銀。」":
            !onDuty&&hint&&Game.Status.Port=="yuegang"?"沈照汐：「回大員時，問林淺要不要上船。」":
            onDuty&&Game.Status.Port=="tayouan"?"林淺：「秤收好，我就回船翻帳。」":"";
        crewInvite.Visible=crewInvite.Text.Length>0;
        crewAsk.Visible=onDuty;
        crewAsk.Text=askLin?"收起林淺的估算":"問林淺怎麼走";
        crewEstimate.Visible=onDuty&&askLin;
        if(linGood!=reportGood){linGood=reportGood;linShowHigh=false;}
        var options=crewEstimate.Visible?Game.LinRoutes(reportGood):System.Array.Empty<FreeCrewRoute>();
        if(options.Length<2)linShowHigh=false;
        crewRoute=options.Length==0?null:options[linShowHigh?1:0];
        crewToggleComparison.Visible=options.Length>1;
        crewToggleComparison.Text=linShowHigh?"看較新報":"看較高舊價";
        crewMark.Visible=crewRoute!=null;
        // Keep the full book as a separate view rather than repeating the same dates below the card.
        intel.Visible=!(crewEstimate.Visible&&crewRoute!=null);
        if(crewRoute is {} r)
        {
            string lead=options.Length>1?(linShowHigh?"價高但舊｜":"較新｜"):"";
            crewEstimate.Text=$"{lead}{r.PortName}　{r.GoodName} {r.Units} 件約 {Money(r.EstimateCents)} 銀。\n"+
                $"{r.Source}・{r.Date}；到岸報齡 {r.ReportAgeAtArrival} 日。\n"+
                $"航程 {r.SailingDays} 日，{(r.NeededSupplies>0?$"添 {r.NeededSupplies} 日糧留 {r.ReserveDays} 日，{Money(r.SupplyCents)} 銀":$"現有糧可到，抵港餘 {r.ReserveDays} 日")}。估價不是承諾。";
            crewMark.Text="海圖標記 "+r.PortName;
        }
        else if(crewEstimate.Visible)
            crewEstimate.Text="林淺：「船上沒這貨，或缺一張能走的港報。」";
        SetMeta("crew_lin_aboard",onDuty);
        SetMeta("crew_lin_route",crewRoute?.Port??"");
    }
}
