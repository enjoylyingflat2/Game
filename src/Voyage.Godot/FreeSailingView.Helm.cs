using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Button helmSwitch=null!,helmCommit=null!;
    private PanelContainer helmPaper=null!;
    private Label helmCaption=null!,helmReview=null!;
    private readonly Button[] helmPorts=new Button[3];
    private readonly string[] helmTargets=new string[3];
    private bool helmOpen,helmWasRunning;
    private string helmPreview="";

    void AddHelm(Control deck)
    {
        helmSwitch=StyleAction("DeckHelm","掌舵 [G]",ToggleHelm);
        deck.AddChild(helmSwitch);
        helmSwitch.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        helmSwitch.OffsetLeft=-154;helmSwitch.OffsetRight=-14;helmSwitch.OffsetTop=-50;helmSwitch.OffsetBottom=-13;
        helmPaper=new PanelContainer{Name="HelmPaper",MouseFilter=MouseFilterEnum.Stop};
        helmPaper.AddThemeStyleboxOverride("panel",Box(new("#eee0bf"),new("#8f7952"),14,12));
        deck.AddChild(helmPaper);
        helmPaper.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        helmPaper.OffsetLeft=-354;helmPaper.OffsetRight=-14;helmPaper.OffsetTop=-284;helmPaper.OffsetBottom=-60;
        var stack=Col(helmPaper);
        helmCaption=Line(stack,"",16,Gold);
        for(int i=0;i<helmPorts.Length;i++)
        {
            int row=i;
            helmPorts[i]=Act(stack,"HelmPort"+i,"",()=>{
                if(!helmOpen||string.IsNullOrEmpty(helmTargets[row]))return;
                helmPreview=helmTargets[row];
                Refresh();
            });
            helmPorts[i].Alignment=HorizontalAlignment.Left;
        }
        helmReview=Line(stack,"",13,Muted);
        helmCommit=Act(stack,"HelmCommit","改航",CommitHelm);
        helmPaper.Hide();helmSwitch.Hide();
    }

    void ToggleHelm()
    {
        if(!deckOpen||!Game.AtSea||Game.TideChoice!=null||surveyShowing)return;
        if(helmOpen){CloseHelm(true);Refresh();return;}
        helmWasRunning=!paused;helmOpen=true;helmPreview="";paused=true;
        detailsOpen=false;picker.Close();Refresh();
        if(helmPorts[0].Visible&&!helmPorts[0].Disabled)helmPorts[0].GrabFocus();
    }

    void CloseHelm(bool resume)
    {
        if(!helmOpen)return;
        helmOpen=false;helmPreview="";
        if(resume&&helmWasRunning&&Game.AtSea&&Game.TideChoice==null&&!surveyShowing)paused=false;
        helmWasRunning=false;
    }

    void RefreshHelm(FreeStatus state)
    {
        bool available=deckStage.Visible&&Game.AtSea&&Game.TideChoice==null&&!surveyShowing;
        if(!available)CloseHelm(false);
        helmSwitch.Visible=available;
        helmSwitch.Text=helmOpen?"收舵圖 [G]":"掌舵 [G]";
        helmPaper.Visible=available&&helmOpen;
        SetMeta("helm_ready",available);
        SetMeta("helm_open",helmPaper.Visible);
        SetMeta("helm_preview",helmPaper.Visible?helmPreview:"");
        if(!helmPaper.Visible)return;
        helmCaption.Text=$"調整航向　現往{Game.PortName(state.Destination)}";
        var choices=Game.Ports.Where(p=>p.Id!=state.Destination)
            .Select(p=>(p.Id,p.Name,Days:Game.DaysTo(p.Id)))
            .OrderBy(p=>p.Days>state.Supplies||p.Days==0)
            .ThenBy(p=>p.Days)
            .ThenBy(p=>p.Id,StringComparer.Ordinal)
            .Take(helmPorts.Length).ToArray();
        for(int i=0;i<helmPorts.Length;i++)
        {
            var b=helmPorts[i];b.Visible=i<choices.Length;helmTargets[i]="";
            if(i>=choices.Length)continue;
            var q=choices[i];
            helmTargets[i]=q.Id;
            b.Text=(helmPreview==q.Id?"已選｜":"")+q.Name+$"  ·  {q.Days} 日" +
                (q.Days>state.Supplies?$"  ·  缺糧 {q.Days-state.Supplies}":"");
            b.SetMeta("helm_target",q.Id);
            b.Disabled=q.Days>state.Supplies||q.Days==0;
        }
        bool can=helmPreview.Length>0&&choices.Any(p=>p.Id==helmPreview&&p.Days>0&&p.Days<=state.Supplies);
        helmCommit.Text=can?"改往 "+Game.PortName(helmPreview):"先選一個港";
        helmCommit.Disabled=!can;
        helmReview.Text=can?$"到港估餘糧 {state.Supplies-Game.DaysTo(helmPreview)} 日。確認才轉向。":
            "船停在此處。只看路線不耗時、不扣糧。";
    }

    void CommitHelm()
    {
        if(!helmOpen||helmCommit.Disabled||!Game.AtSea||Game.TideChoice!=null||surveyShowing)return;
        var target=helmPreview;
        var state=Game.Status;
        int trip=Game.DaysTo(target);
        if(trip<1||trip>state.Supplies||target==state.Destination)return;
        CloseHelm(false);
        CommitCourse(target);
    }
}
