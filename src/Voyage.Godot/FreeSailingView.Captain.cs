using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Control cabin=null!;
    private TextureRect cabinPainting=null!;
    private Button cabinButton=null!,cabinExit=null!;
    private Label cabinLine=null!;
    private readonly VBoxContainer[] cabinRows=new VBoxContainer[2];
    private readonly Label[] cabinTitles=new Label[2],cabinDetails=new Label[2];
    private readonly Button[] cabinMarks=new Button[2],cabinMarket=new Button[2];
    private FreeCaptainBrief[] cabinBrief=[];
    private bool cabinOpen,cabinWasRunning;

    void AddCabinSwitch(HBoxContainer footer)
    {
        cabinButton=Act(footer,"CaptainCabin","船長室 [C]",ToggleCabin);
        cabinButton.Hide();
    }

    void AddCabinView()
    {
        cabin=new Control{Name="CabinView",MouseFilter=MouseFilterEnum.Stop,ZIndex=12};
        AddChild(cabin);cabin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var screen=new Panel{MouseFilter=MouseFilterEnum.Ignore};
        screen.AddThemeStyleboxOverride("panel",Box(new("#263e35"),new("#b7a17a"),0,0));
        cabin.AddChild(screen);screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        const string asset="res://Art/Ui/captain-cabin-b.webp";
        cabinPainting=new TextureRect{Name="CaptainCabinPainting",MouseFilter=MouseFilterEnum.Ignore,
            Texture=ResourceLoader.Exists(asset)?GD.Load<Texture2D>(asset):null,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
        cabin.AddChild(cabinPainting);
        cabinPainting.AnchorRight=.64f;cabinPainting.AnchorBottom=1;
        cabinPainting.OffsetLeft=14;cabinPainting.OffsetTop=14;
        cabinPainting.OffsetRight=-6;cabinPainting.OffsetBottom=-14;

        var sidebar=new PanelContainer();
        sidebar.AddThemeStyleboxOverride("panel",Box(new("#f1e4c8"),new("#b69a68"),18,17));
        cabin.AddChild(sidebar);
        sidebar.AnchorLeft=.64f;sidebar.AnchorRight=1;sidebar.AnchorBottom=1;
        sidebar.OffsetLeft=5;sidebar.OffsetRight=-14;sidebar.OffsetTop=14;sidebar.OffsetBottom=-14;
        var rail=Col(sidebar);
        Line(rail,"海信號  /  船長室",15,Muted);
        var top=Row(rail);
        Line(top,"紀行舟",29,Ink,false).SizeFlagsHorizontal=SizeFlags.ExpandFill;
        cabinExit=Act(top,"CaptainCabinBack","回航 [Esc]",()=>CloseCabin(true));
        cabinLine=Line(rail,"",15,Gold);
        var scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical=SizeFlags.ExpandFill,FollowFocus=true};
        rail.AddChild(scroll);
        var notes=Col(scroll);notes.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        for(int i=0;i<cabinRows.Length;i++)
        {
            int n=i;
            var ticket=new PanelContainer();
            ticket.AddThemeStyleboxOverride("panel",Box(new("#f8efd9"),new("#c8b48c"),13,11));
            notes.AddChild(ticket);
            var card=cabinRows[i]=Col(ticket);
            cabinTitles[i]=Line(card,"",19,Ink);
            cabinDetails[i]=Line(card,"",15,Muted);
            var row=Row(card);
            cabinMarks[i]=Act(row,"CaptainMark"+i,"標到海圖",()=>MarkCabinRoute(n));
            cabinMarket[i]=Act(row,"CaptainMarket"+i,"查本港貨",()=>ReadCabinMarket(n));
        }
        Line(rail,"看報不耗時。標記只畫在海圖上，不會自行出港。",13,Muted);
        SetMeta("captain_art_ready",cabinPainting.Texture!=null);
        cabin.Hide();
    }

    void RefreshCabin()
    {
        cabinButton.Visible=cabinPainting.Texture!=null;
        cabinButton.Disabled=Game.TideChoice!=null||surveyShowing;
        SetMeta("captain_cabin_open",cabinOpen);
        if(!cabinOpen)return;
        cabinBrief=Game.CaptainBrief();
        cabinLine.Text=cabinBrief.Length>0?"下一趟要做什麼？":"這一帶暫時沒有可信的新航訊。";
        string here=Game.Status.Port;
        for(int i=0;i<cabinRows.Length;i++)
        {
            ((PanelContainer)cabinRows[i].GetParent()).Visible=i<cabinBrief.Length;
            if(i>=cabinBrief.Length)continue;
            var card=cabinBrief[i];
            cabinTitles[i].Text=card.Heading;
            cabinDetails[i].Text=card.Detail;
            cabinMarks[i].Visible=card.Port!=here;
            cabinMarks[i].Text="標記 "+Game.PortName(card.Port);
            cabinMarks[i].SetMeta("captain_target",card.Port);
            bool shop=card.Activity=="rig"&&here=="yuegang";
            bool invite=card.Activity=="invite-lin"&&Game.LinCanBoard;
            bool depot=card.Activity=="macau-depot"&&CanOpenMacau;
            cabinMarket[i].Visible=card.CanPreviewMarket||shop||invite||depot;
            cabinMarket[i].Text=shop?"到造船棚":invite?"去找林淺":depot?"進寄棧":"查本港貨";
        }
        SetMeta("captain_brief_count",cabinBrief.Length);
    }

    void CycleCabinFocus(bool backwards)
    {
        var all=new[]{cabinExit,cabinMarks[0],cabinMarket[0],cabinMarks[1],cabinMarket[1]}
            .Where(button=>button.IsVisibleInTree()&&!button.Disabled).ToArray();
        var focused=GetViewport().GuiGetFocusOwner();
        int at=Array.FindIndex(all,button=>button==focused);
        int next=at<0?0:(at+(backwards?all.Length-1:1))%all.Length;
        all[next].GrabFocus();
    }

    void ToggleCabin()
    {
        if(cabinOpen){CloseCabin(true);return;}
        if(cabinPainting.Texture==null||Game.TideChoice!=null||surveyShowing)return;
        CloseHelm(true);
        cabinWasRunning=!paused&&Game.AtSea;
        paused=true;picker.Close();
        cabinOpen=true;cabin.Show();Refresh();
        cabinExit.GrabFocus();
    }

    void CloseCabin(bool restore)
    {
        if(!cabinOpen)return;
        cabinOpen=false;cabin.Hide();
        if(restore&&cabinWasRunning&&Game.AtSea&&Game.TideChoice==null&&!surveyShowing)paused=false;
        cabinWasRunning=false;
        Refresh();
    }

    void MarkCabinRoute(int row)
    {
        if(!cabinOpen||row>=cabinBrief.Length)return;
        string target=cabinBrief[row].Port;
        if(target==Game.Status.Port)return;
        CloseCabin(false);
        Select(target);
    }

    void ReadCabinMarket(int row)
    {
        if(!cabinOpen||row>=cabinBrief.Length||Game.AtSea)return;
        var c=cabinBrief[row];
        if(c.Activity=="rig"&&Game.Status.Port=="yuegang")
        {
            CloseCabin(false);OpenWorkshop();return;
        }
        if(c.Activity=="invite-lin"&&Game.LinCanBoard)
        {
            CloseCabin(false);
            if(!landing.Visible)EnterHarbor();
            Page("tavern");ShowTavernTopic(true);return;
        }
        if(c.Activity=="macau-depot"&&CanOpenMacau)
        {
            CloseCabin(false);OpenMacauRoom();return;
        }
        if(!c.CanPreviewMarket||c.Good.Length==0||c.Quantity<1)return;
        CloseCabin(false);
        good=c.Good;quantity.Value=c.Quantity;Page("market");
    }
}
