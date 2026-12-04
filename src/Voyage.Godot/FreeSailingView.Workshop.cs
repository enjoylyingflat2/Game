using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Control workshopView=null!;
    private TextureRect workshopPaint=null!;
    private Button workshopExit=null!,rigWide=null!,rigLight=null!,rigCommit=null!;
    private Label workshopMain=null!,workshopDetails=null!;
    private bool workshopOpen;
    private string draftRig="";

    void AddWorkshop()
    {
        workshopView=new Control{Name="WorkshopView",MouseFilter=MouseFilterEnum.Stop,ZIndex=13};
        AddChild(workshopView);workshopView.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var wash=new ColorRect{Color=new Color("#293f36"),MouseFilter=MouseFilterEnum.Ignore};
        workshopView.AddChild(wash);wash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        const string art="res://Art/Ports/yuegang/workshop-b.webp";
        workshopPaint=new TextureRect{Name="WorkshopPainting",MouseFilter=MouseFilterEnum.Ignore,
            Texture=ResourceLoader.Exists(art)?GD.Load<Texture2D>(art):null,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered};
        workshopView.AddChild(workshopPaint);
        workshopPaint.AnchorRight=.68f;workshopPaint.AnchorBottom=1;
        workshopPaint.OffsetLeft=14;workshopPaint.OffsetTop=14;workshopPaint.OffsetRight=-6;workshopPaint.OffsetBottom=-14;
        var right=new PanelContainer();
        right.AddThemeStyleboxOverride("panel",Box(new("#f1e4c8"),new("#bc986a"),18,15));
        workshopView.AddChild(right);
        right.AnchorLeft=.68f;right.AnchorRight=1;right.AnchorBottom=1;
        right.OffsetLeft=5;right.OffsetRight=-14;right.OffsetTop=14;right.OffsetBottom=-14;
        var column=Col(right);
        Line(column,"月港 / 造船棚",16,Muted);
        var title=Row(column);
        Line(title,"海信號",25,Ink,false).SizeFlagsHorizontal=SizeFlags.ExpandFill;
        workshopExit=Act(title,"WorkshopBack","回碼頭 [Esc]",CloseWorkshop);
        workshopMain=Line(column,"",16,Ink);
        rigWide=Act(column,"RigWide","加梁寬艙",()=>PickRig("wide"));
        rigLight=Act(column,"RigLight","調風索",()=>PickRig("light"));
        workshopDetails=Line(column,"",15,Muted);
        rigCommit=Act(column,"RigCommit","確認安裝",InstallRig);
        SetMeta("workshop_art_ready",workshopPaint.Texture!=null);
        workshopView.Hide();
    }

    void OpenWorkshop()
    {
        if(!Game.Workshop.Here||workshopView==null||workshopPaint.Texture==null||workshopOpen)return;
        if(cabinOpen)CloseCabin(false);
        picker.Close();
        draftRig="";workshopOpen=true;workshopView.Show();Refresh();
        workshopExit.GrabFocus();
    }

    void CloseWorkshop()
    {
        workshopOpen=false;workshopView.Hide();draftRig="";
        Refresh();
    }

    void CycleWorkshopFocus(bool backwards)
    {
        var all=new[]{workshopExit,rigWide,rigLight,rigCommit}
            .Where(button=>button.IsVisibleInTree()&&!button.Disabled).ToArray();
        var focus=GetViewport().GuiGetFocusOwner();
        int at=Array.FindIndex(all,button=>button==focus);
        int next=at<0?0:(at+(backwards?all.Length-1:1))%all.Length;
        all[next].GrabFocus();
    }

    void PickRig(string option)
    {
        if(!workshopOpen||!Game.Workshop.CanInstall)return;
        draftRig=option;Refresh();
    }

    void InstallRig()
    {
        if(!workshopOpen||draftRig.Length==0||!Game.InstallRig(draftRig))return;
        draftRig="";
        feedback.Traded("船裝已完成","−"+Money(FreeVoyage.RefitCostCents)+" 銀 · 支出",false);
        ShowEvent();Refresh();workshopExit.GrabFocus();
    }

    void RefreshWorkshop()
    {
        SetMeta("workshop_open",workshopOpen);
        if(!workshopOpen)return;
        var state=Game.Workshop;
        SetMeta("workshop_rig",state.Installed);
        SetMeta("workshop_can_install",state.CanInstall);
        bool undecided=state.Installed=="";
        rigWide.Visible=rigLight.Visible=rigCommit.Visible=undecided;
        rigWide.Disabled=rigLight.Disabled=!state.CanInstall;
        rigWide.Text=(draftRig=="wide"?"已選｜":"")+$"加梁寬艙　+{FreeVoyage.RefitExtraHold} 艙";
        rigLight.Text=(draftRig=="light"?"已選｜":"")+"調風索　每趟多一次借風";
        rigCommit.Disabled=!state.CanInstall||draftRig=="";
        rigCommit.Text=draftRig==""?"先挑一項":$"付 {Money(state.Cost)} 銀，裝上"+(draftRig=="wide"?"寬艙":"新風索");
        workshopMain.Text=state.Installed switch
        {
            "wide"=>$"海信號已加梁。實際可載貨 {state.Capacity} 件。",
            "light"=>$"海信號已調風索。每一趟最多借風 {state.Rushes} 次。",
            _ when !state.Unlocked=>"船匠：「先走完一張會安真帳，或把兩筆潮色交出去。你才知道這船哪裡不合手。」",
            _=>$"你跑過一趟自己的路。二選一，都要 {Money(state.Cost)} 銀；這艘只整一次。"
        };
        workshopDetails.Text=state.Installed!=""?"本港不替同一艘再換第二套。想怎麼跑，仍由你定。":
            !state.Unlocked?"先看也沒關係，不耗糧、不扣銀。":
            !state.CanInstall?"現銀不夠，日後順路再來。":
            draftRig=="wide"?"艙大，港口每窗買入限額照舊。":
            draftRig=="light"?"仍要順風和備糧，每次依舊耗三日糧、行兩日路。":"看規格不扣款。";
    }
}
