using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    bool askLin;
    Button crewAsk=null!,crewMark=null!,crewJoin=null!;
    Label crewEstimate=null!,crewInvite=null!;
    FreeCrewRoute? crewRoute;

    void AddCrewReportControls()
    {
        crewAsk=Act(reports,"AskLin","問林淺怎麼走",()=>{askLin=!askLin;Refresh();});
        crewEstimate=Line(reports,"",15,Gold);
        crewMark=Act(reports,"MarkLinRoute","在海圖標記",()=>{
            if(crewRoute is {} route)Select(route.Port);
        });
    }
    void AddCrewTavernControls()
    {
        crewInvite=Line(tavern,"",15,Gold);
        crewJoin=Act(tavern,"RecruitLin","邀林淺上船",()=>{
            if(!Game.RecruitLin())return;
            ShowEvent();Refresh();
        });
    }
    void RefreshCrew()
    {
        bool onDuty=Game.LinAboard;
        crewJoin.Visible=Game.LinCanBoard;
        bool hint=Game.CourierLetter?.Phase=="returned";
        crewInvite.Text=Game.LinCanBoard?"林淺：「下趟我可以跟你走。貨先過秤，老消息可別當現銀。」":
            !onDuty&&hint&&Game.Status.Port=="yuegang"?"沈照汐：「若再到大員，問問林淺要不要跟船吧。」":
            onDuty&&Game.Status.Port=="tayouan"?"林淺：「回船再翻帳。我在岸上把秤收好。」":"";
        crewInvite.Visible=crewInvite.Text.Length>0;
        crewAsk.Visible=onDuty;
        crewAsk.Text=askLin?"收起林淺的估算":"問林淺怎麼走";
        crewEstimate.Visible=onDuty&&askLin;
        crewRoute=crewEstimate.Visible?Game.LinRoute(reportGood):null;
        crewMark.Visible=crewRoute!=null;
        if(crewRoute is {} r)
        {
            crewEstimate.Text=$"{r.PortName}　{r.GoodName} {r.Units} 件，估 {Money(r.EstimateCents)} 銀。\n"+
                $"{r.Source}・{r.Date}；到岸報齡 {r.ReportAgeAtArrival} 日。\n"+
                $"航程 {r.SailingDays} 日，{(r.NeededSupplies>0?$"另添 {r.NeededSupplies} 日糧，約 {Money(r.SupplyCents)} 銀":$"現有糧可到，抵港餘 {r.ReserveDays} 日")}。估價不是承諾。";
            crewMark.Text="海圖標記 "+r.PortName;
        }
        else if(crewEstimate.Visible)
            crewEstimate.Text="林淺：「這貨還沒上船，或沒有已知又走得成的港報。」";
        SetMeta("crew_lin_aboard",onDuty);
        SetMeta("crew_lin_route",crewRoute?.Port??"");
    }
}
