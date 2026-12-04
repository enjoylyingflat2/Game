using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private const string ManilaPaintingPath="res://Art/Ports/manila/receiving-house-b.webp";
    private Control manilaRoom=null!;
    private TextureRect manilaPainting=null!;
    private Label manilaBrief=null!,manilaJournal=null!,manilaDate=null!,manilaBookRows=null!;
    private VBoxContainer manilaRacePage=null!,manilaBookPage=null!;
    private Button manilaExit=null!,manilaWait=null!,manilaSend=null!,manilaMark=null!,manilaStock=null!,manilaRaceTab=null!,manilaBookTab=null!,manilaTrade=null!;
    private readonly VBoxContainer[] manilaCards=new VBoxContainer[2];
    private readonly Label[] manilaTitles=new Label[2],manilaFacts=new Label[2];
    private readonly Button[] manilaChoose=new Button[2];
    private FreeManilaLead[] manilaLeads=[];
    private string manilaSelected="";
    private bool manilaOpen,manilaReadingBook;

    private bool CanOpenManila=>Game.Status.Port=="manila"&&manilaPainting.Texture!=null;

    private void AddManilaRoom()
    {
        manilaRoom=new Control{Name="ManilaReceivingHouse",MouseFilter=MouseFilterEnum.Stop,ZIndex=14};
        AddChild(manilaRoom);manilaRoom.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade=new Panel{MouseFilter=MouseFilterEnum.Ignore};
        shade.AddThemeStyleboxOverride("panel",Box(new("#20392e"),new("#836c52"),0,0));
        manilaRoom.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        manilaPainting=new TextureRect{Name="ManilaReceivingPainting",MouseFilter=MouseFilterEnum.Ignore,
            Texture=ResourceLoader.Exists(ManilaPaintingPath)?GD.Load<Texture2D>(ManilaPaintingPath):null,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
        manilaRoom.AddChild(manilaPainting);
        manilaPainting.AnchorRight=.64f;manilaPainting.AnchorBottom=1;
        manilaPainting.OffsetLeft=14;manilaPainting.OffsetTop=14;manilaPainting.OffsetRight=-5;manilaPainting.OffsetBottom=-14;

        var panel=new PanelContainer();
        panel.AddThemeStyleboxOverride("panel",Box(new("#f1e6cb"),new("#c4a57a"),19,15));
        manilaRoom.AddChild(panel);
        panel.AnchorLeft=.64f;panel.AnchorRight=1;panel.AnchorBottom=1;
        panel.OffsetLeft=4;panel.OffsetRight=-14;panel.OffsetTop=14;panel.OffsetBottom=-14;
        var column=Col(panel);
        manilaDate=Line(column,"馬尼拉 / 河口收貨所",15,Muted);
        var title=Row(column);
        Line(title,"羅莎的收貨所",26,Ink,false).SizeFlagsHorizontal=SizeFlags.ExpandFill;
        manilaExit=Act(title,"ManilaBack","回海圖 [Esc]",CloseManilaRoom);
        var tabs=Row(column);
        manilaRaceTab=Act(tabs,"ManilaRaceTab","河口快信",()=>ShowManilaPage(false));
        manilaBookTab=Act(tabs,"ManilaBookTab","本港收貨簿",()=>ShowManilaPage(true));
        manilaRacePage=Col(column);
        manilaBookPage=Col(column);
        var paperBook=new PanelContainer();
        paperBook.AddThemeStyleboxOverride("panel",Box(new("#f9efd8"),new("#c7ac7c"),12,9));
        manilaBookPage.AddChild(paperBook);
        var book=Col(paperBook);
        Line(book,"最近五日 ／ 已成交",18,Ink);
        manilaBookRows=Line(book,"",15,Muted);
        manilaTrade=Act(manilaBookPage,"ManilaLocalTrade","去交易所看本港買賣",()=>{
            if(!manilaOpen||!CanOpenManila)return;
            CloseManilaRoom();Page("market");DeskTop();
        });
        manilaBrief=Line(manilaRacePage,"",16,Gold);
        for(int i=0;i<manilaCards.Length;i++)
        {
            int at=i;
            var paper=new PanelContainer();
            paper.AddThemeStyleboxOverride("panel",Box(new("#f9efd8"),new("#c7ac7c"),12,9));
            manilaRacePage.AddChild(paper);
            var card=manilaCards[i]=Col(paper);
            manilaTitles[i]=Line(card,"",18,Ink);
            manilaFacts[i]=Line(card,"",14,Muted);
            manilaChoose[i]=Act(card,"ManilaLead"+i,"挑這張",()=>SelectManilaLead(at));
        }
        var actions=Row(manilaRacePage);
        manilaWait=Act(actions,"ManilaWait","等一天看新單",WaitDay);
        manilaSend=Act(actions,"ManilaSend","",TakeManilaPacket);
        manilaMark=Act(actions,"ManilaMark","標記交信港",MarkManilaPort);
        manilaStock=Act(manilaRacePage,"ManilaStock","補足航糧",StockManilaRoute);
        var filler=new Control{SizeFlagsVertical=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore};column.AddChild(filler);
        Line(column,"收貨員羅莎：簿上是已經做成的生意，不是下一艘船的承諾。",14,Muted);
        manilaJournal=Line(journal,"",15,Muted);
        manilaJournal.Hide();
        SetMeta("manila_art_ready",manilaPainting.Texture!=null);
        manilaRoom.Hide();
    }

    private void OpenManilaRoom()
    {
        if(!CanOpenManila||manilaOpen)return;
        picker.Close();
        manilaSelected="";
        manilaReadingBook=Game.ManilaDispatch is {Stage:not "active"}||
            (Game.ManilaDispatch==null&&Game.ManilaLeads().Length==0);
        manilaOpen=true;manilaRoom.Show();Refresh();
        manilaExit.GrabFocus();
    }

    private void CloseManilaRoom()
    {
        manilaOpen=false;manilaRoom.Hide();manilaSelected="";Refresh();enterHarbor.GrabFocus();
    }

    private void ShowManilaPage(bool book)
    {
        manilaReadingBook=book;RefreshManila();
    }

    private void CycleManilaFocus(bool backwards)
    {
        var buttons=new[]{manilaExit,manilaRaceTab,manilaBookTab,manilaChoose[0],manilaChoose[1],manilaWait,manilaSend,manilaMark,manilaStock,manilaTrade}
            .Where(x=>x.IsVisibleInTree()&&!x.Disabled).ToArray();
        var owner=GetViewport().GuiGetFocusOwner();
        int current=Array.FindIndex(buttons,b=>b==owner);
        buttons[current<0?0:(current+(backwards?buttons.Length-1:1))%buttons.Length].GrabFocus();
    }

    private void SelectManilaLead(int at)
    {
        if(!manilaOpen||at>=manilaLeads.Length||manilaChoose[at].Disabled)return;
        manilaSelected=manilaLeads[at].Vessel;
        RefreshManila();
        manilaSend.GrabFocus();
    }

    private void TakeManilaPacket()
    {
        if(!manilaOpen||!Game.AcceptManilaDispatch(manilaSelected))return;
        manilaSelected="";ShowEvent();Refresh();
        manilaMark.GrabFocus();
    }

    private void MarkManilaPort()
    {
        if(Game.ManilaDispatch is not {Stage:"active",Lead:{} lead})return;
        CloseManilaRoom();
        Select(lead.Port);
        DeskTop();
    }

    private FreeManilaLead? ChosenManilaLead()=>Game.ManilaDispatch is {Stage:"active",Lead:{} lead}
        ?lead:manilaLeads.FirstOrDefault(x=>x.Vessel==manilaSelected);

    private int ManilaStockNeed(FreeManilaLead lead)=>Math.Max(0,Math.Min(120,Game.DaysTo(lead.Port)+5)-Game.Status.Supplies);

    private void StockManilaRoute()
    {
        if(!manilaOpen||ChosenManilaLead() is not {} lead)return;
        int need=ManilaStockNeed(lead);
        if(need>0&&Game.Status.Cash>=need*World.SupplyCents)Command(()=>Game.Refill(need));
    }

    private void RefreshManila()
    {
        if(manilaOpen&&!CanOpenManila){manilaOpen=false;manilaRoom.Hide();}
        var state=Game.ManilaDispatch;
        SetMeta("manila_room_open",manilaOpen);
        SetMeta("manila_dispatch",state?.Stage??"");
        manilaJournal.Visible=state!=null;
        manilaJournal.Text=state is {Lead:{} log} ? state.Stage switch
        {
            "active"=>$"河口快信｜{log.PortName}，最遲 {log.DueDate}，也不能晚過{log.Name}。",
            "delivered"=>$"河口快信已交到{log.PortName}｜入帳 {Money(FreeVoyage.ManilaReceipt)} 銀（含押銀）。",
            _=>$"河口快信錯過{log.PortName}的頭封；押銀不退。"
        }:"";
        if(!manilaOpen)return;
        manilaLeads=Game.ManilaLeads();
        SetMeta("manila_leads",manilaLeads.Length);
        manilaRacePage.Visible=!manilaReadingBook;manilaBookPage.Visible=manilaReadingBook;
        manilaRaceTab.Modulate=manilaReadingBook?Colors.White:new Color("#d0ad73");
        manilaBookTab.Modulate=manilaReadingBook?new Color("#d0ad73"):Colors.White;
        SetMeta("manila_local_visible",manilaReadingBook);
        if(manilaReadingBook)
        {
            var local=Game.ManilaLocalBook();
            manilaBookRows.Text=local.Length==0?"最近五日本港沒有成交記錄。仍可去交易所看現價。":string.Join("\n",local);
            SetMeta("manila_local_receipts",local.Length);
            SetMeta("manila_local_has_offer",local.Any(x=>x.Contains("交船單",StringComparison.Ordinal)));
        }
        bool anySignup=false;
        var status=Game.Status;
        manilaDate.Text=$"馬尼拉 / 河口收貨所\n{status.Date}　銀 {Money(status.Cash)}　糧 {status.Supplies} 日";
        for(int i=0;i<manilaCards.Length;i++)
        {
            ((PanelContainer)manilaCards[i].GetParent()).Visible=i<manilaLeads.Length;
            if(i>=manilaLeads.Length)continue;
            var lead=manilaLeads[i];
            bool eligible=lead.Margin>=-Game.SailUsesLeft&&status.Cash>=FreeVoyage.ManilaDeposit;
            anySignup|=eligible;
            manilaTitles[i].Text=$"{lead.PortName}　/　{lead.Name}";
            manilaFacts[i].Text=$"{lead.DepartureDate} 真正出港，估 {lead.DueDate} 到。\n"+
                $"我方約 {lead.Eta} 日；"+(lead.Margin>=0?$"估計餘裕 {lead.Margin} 日。":$"估慢 {-lead.Margin} 日，須有可用順風。")+
                (lead.EnoughFood?"":" 糧不夠直航。");
            manilaChoose[i].Disabled=!eligible;
            manilaChoose[i].Text=manilaSelected==lead.Vessel?"已選這張":"挑這張";
        }
        manilaBrief.Text=state is {Lead:{} ticket}?state.Stage switch
        {
            "active"=>$"把真信送到{ticket.PortName}。不能晚過{ticket.Name}，最遲 {ticket.DueDate}。可帶別的貨同行。",
            "delivered"=>"你把信先帶到。下一趟不用等我。",
            _=>"先到的船已送信。別拿貨去追一張過時的單。"
        }:manilaLeads.Length==0?"還沒有趕得上的頭信。不用空等，本港收貨簿有已成交的記錄。":
            $"先到或同日入港，收 {Money(FreeVoyage.ManilaReceipt)} 銀（含押銀）；錯過只失 {Money(FreeVoyage.ManilaDeposit)} 銀。";
        manilaWait.Visible=state==null;
        manilaSend.Visible=state==null&&anySignup;
        manilaSend.Disabled=manilaSelected.Length==0||!manilaLeads.Any(x=>x.Vessel==manilaSelected&&x.Margin>=-Game.SailUsesLeft);
        manilaSend.Text=$"付 {Money(FreeVoyage.ManilaDeposit)} 銀接信";
        manilaMark.Visible=state?.Stage=="active";
        int needed=ChosenManilaLead() is {} chosen?ManilaStockNeed(chosen):0;
        manilaStock.Visible=needed>0;
        manilaStock.Disabled=status.Cash<needed*World.SupplyCents;
        manilaStock.Text=$"補足航程＋5 日｜買 {needed} 日糧，{Money(needed*World.SupplyCents)} 銀";
    }
}
