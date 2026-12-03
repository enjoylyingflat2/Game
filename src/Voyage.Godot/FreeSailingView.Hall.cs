using Godot;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    bool hallOpen;
    string hallPort="";
    Button hallToggle=null!,hallUpgrade=null!;
    VBoxContainer hallPanel=null!;
    Label hallFact=null!;

    void AddHallControls(HBoxContainer actions)
    {
        hallToggle=Act(actions,"LocalHallToggle","本港商館",()=>{hallOpen=!hallOpen;Refresh();});
        hallToggle.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        hallPanel=Col(market);
        hallFact=Line(hallPanel,"",15,Ivory);
        hallUpgrade=Act(hallPanel,"LocalHallUpgrade","",()=>{
            if(Game.LocalHall(good) is not {CanBuild:true})return;
            var paid=Game.UpgradeHall();
            if(paid.Ok)feedback.Traded("商館登記","−"+Money(paid.Cents)+" 銀 · 支出",false);
            ShowEvent();Refresh();
        });
    }

    void RefreshHall(bool dock)
    {
        var port=Game.Status.Port;
        if(hallPort!=port){hallPort=port;hallOpen=false;}
        hallToggle.Disabled=!dock;
        hallToggle.Text=hallOpen?"收起商館":"本港商館";
        var hall=hallOpen&&dock?Game.LocalHall(good):null;
        hallPanel.Visible=hall!=null;
        if(hall is not {} current)return;
        SetMeta("local_hall_level",current.Level);
        SetMeta("local_hall_cost",current.NextCostCents);
        SetMeta("local_hall_quota",current.WindowQuota);
        hallFact.Text=$"{current.PortName}商館　{current.Level} 級\n"+
            $"{current.GoodName}一窗上限 {current.WindowQuota} 件"+
            (current.Level<3?$" → {current.NextWindowQuota} 件":"")+
            "。庫存、錢與艙位仍會限制。";
        hallUpgrade.Disabled=!current.CanBuild;
        hallUpgrade.Text=current.Level>=3?"已是最高三級":current.CanBuild?
            $"升 {current.Level+1} 級 · 支付 {Money(current.NextCostCents)} 銀":
            $"船銀不足 · 需 {Money(current.NextCostCents)} 銀";
    }
}
