using System;
using System.Linq;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    const string MacauDepotArt="res://Art/Ports/macau/storeroom-b.webp";
    Control macauRoom=null!;
    TextureRect macauPainting=null!;
    Label macauDate=null!,macauSummary=null!,macauLot=null!,macauSize=null!,macauHint=null!,macauJournal=null!;
    Button macauExit=null!,macauGoods=null!,macauLess=null!,macauMore=null!,macauPlace=null!,macauTake=null!;
    int depotQuantity=1;
    string depotGood="",depotFeedback="";
    bool macauOpen;
    bool CanOpenMacau=>Game.Status.Port=="macau"&&macauPainting.Texture!=null;

    void AddMacauRoom()
    {
        macauRoom=new Control{Name="MacauDepotRoom",MouseFilter=MouseFilterEnum.Stop,ZIndex=14};
        AddChild(macauRoom);macauRoom.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade=new Panel{MouseFilter=MouseFilterEnum.Ignore};
        shade.AddThemeStyleboxOverride("panel",Box(new("#253c32"),new("#9d7e5f"),0,0));
        macauRoom.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        macauPainting=new TextureRect{Name="MacauDepotPainting",MouseFilter=MouseFilterEnum.Ignore,
            Texture=ResourceLoader.Exists(MacauDepotArt)?GD.Load<Texture2D>(MacauDepotArt):null,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
        macauRoom.AddChild(macauPainting);macauPainting.AnchorRight=.64f;macauPainting.AnchorBottom=1;
        macauPainting.OffsetLeft=14;macauPainting.OffsetTop=14;macauPainting.OffsetRight=-6;macauPainting.OffsetBottom=-14;
        var sidebar=new PanelContainer();
        sidebar.AddThemeStyleboxOverride("panel",Box(new("#f0e5ca"),new("#bfa278"),19,15));
        macauRoom.AddChild(sidebar);sidebar.AnchorLeft=.64f;sidebar.AnchorRight=1;sidebar.AnchorBottom=1;
        sidebar.OffsetLeft=4;sidebar.OffsetRight=-14;sidebar.OffsetTop=14;sidebar.OffsetBottom=-14;
        var column=Col(sidebar);
        macauDate=Line(column,"澳門 ／ 藍花寄棧",15,Muted);
        var head=Row(column);
        Line(head,"暫放一箱貨",25,Ink,false).SizeFlagsHorizontal=SizeFlags.ExpandFill;
        macauExit=Act(head,"MacauBack","回海圖 [Esc]",CloseMacauRoom);
        macauSummary=Line(column,"",16,Gold);
        var ticket=new PanelContainer();
        ticket.AddThemeStyleboxOverride("panel",Box(new("#fbefd8"),new("#c8ac7c"),13,10));
        column.AddChild(ticket);
        var list=Col(ticket);
        macauGoods=Act(list,"MacauDepotGoods","下一種貨",CycleDepotGoods);
        macauLot=Line(list,"",16,Muted);
        var count=Row(list);
        macauLess=Act(count,"MacauDepotLess","－",()=>ChangeDepotQuantity(-1));
        macauSize=Line(count,"",18,Ink,false);
        macauSize.HorizontalAlignment=HorizontalAlignment.Center;macauSize.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        macauMore=Act(count,"MacauDepotMore","＋",()=>ChangeDepotQuantity(1));
        macauPlace=Act(list,"MacauDepotPlace","寄放",()=>UseMacauDepot(true));
        macauTake=Act(list,"MacauDepotTake","取回",()=>UseMacauDepot(false));
        macauHint=Line(column,"",15,Muted);
        column.AddChild(new Control{SizeFlagsVertical=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore});
        Line(column,"周婉齡：「留一箱在岸上，不代表你要在壞價賣掉。要拿，親自回來。」",14,Muted);
        macauJournal=Line(journal,"",15,Muted);
        macauJournal.Hide();
        SetMeta("macau_depot_art_ready",macauPainting.Texture!=null);macauRoom.Hide();
    }

    void OpenMacauRoom()
    {
        if(!CanOpenMacau||macauOpen)return;
        picker.Close();depotQuantity=1;depotGood="";depotFeedback="";
        macauOpen=true;macauRoom.Show();Refresh();macauExit.GrabFocus();
    }
    void CloseMacauRoom()
    {
        macauOpen=false;macauRoom.Hide();Refresh();enterHarbor.GrabFocus();
    }
    FreeDepotLot? DepotSelection(FreeDepotStatus book)=>book.Lots.FirstOrDefault(g=>g.Good==depotGood)??book.Lots.FirstOrDefault();
    void CycleDepotGoods()
    {
        var lots=Game.MacauDepot.Lots;
        if(lots.Length<2)return;
        int previous=Array.FindIndex(lots,x=>x.Good==depotGood);
        depotGood=lots[(previous+1)%lots.Length].Good;depotQuantity=1;depotFeedback="";
        RefreshMacauRoom();
    }
    void ChangeDepotQuantity(int delta)
    {
        depotQuantity=Math.Clamp(depotQuantity+delta,1,FreeVoyage.MacauDepotCapacity);RefreshMacauRoom();
    }
    void UseMacauDepot(bool place)
    {
        if(!macauOpen||depotGood=="")return;
        var result=place?Game.StoreAtMacau(depotGood,depotQuantity):Game.RetrieveAtMacau(depotGood,depotQuantity);
        if(!result.Ok)return;
        depotFeedback=Game.LastEvent?.Message??"貨已移動。";
        depotQuantity=1;ShowEvent();Refresh();
        if(!macauGoods.Disabled)macauGoods.GrabFocus();else macauExit.GrabFocus();
    }
    void CycleMacauFocus(bool backwards)
    {
        var active=new[]{macauExit,macauGoods,macauLess,macauMore,macauPlace,macauTake}
            .Where(x=>x.IsVisibleInTree()&&!x.Disabled).ToArray();
        var focus=GetViewport().GuiGetFocusOwner();
        int prev=Array.FindIndex(active,b=>b==focus);
        active[prev<0?0:(prev+(backwards?active.Length-1:1))%active.Length].GrabFocus();
    }
    void RefreshMacauRoom()
    {
        var book=Game.MacauDepot;
        macauJournal.Visible=book.Used>0;
        macauJournal.Text=$"澳門藍花寄棧｜寄放 {book.Used} 件。只可在澳門取貨，不算船上。";
        SetMeta("macau_depot_open",macauOpen);
        SetMeta("macau_depot_used",book.Used);
        if(!macauOpen)return;
        if(!book.Here){macauOpen=false;macauRoom.Hide();SetMeta("macau_depot_open",false);return;}
        macauDate.Text=$"澳門 ／ 藍花寄棧\n{Game.Status.Date}　銀 {Money(book.Cash)}";
        macauSummary.Text=$"寄棧 {book.Used}/{book.Maximum} 件　•　你船空艙 {book.AboardFree} 件";
        var lot=DepotSelection(book);
        depotGood=lot?.Good??"";
        int canPlace=Math.Min(Math.Max(0,(lot?.Aboard??0)-(lot?.Reserved??0)),book.Maximum-book.Used);
        int canTake=Math.Min(lot?.Stored??0,book.AboardFree);
        int largest=Math.Max(1,Math.Max(canPlace,canTake));
        depotQuantity=Math.Clamp(depotQuantity,1,largest);
        long fee=depotQuantity*FreeVoyage.MacauStoreUnitCents;
        macauGoods.Text=lot==null?"目前沒有可寄或可領的貨":lot.Name+(book.Lots.Length>1?" 　↻":"");
        macauGoods.Disabled=book.Lots.Length<=1;
        macauLot.Text=lot==null?"船進澳門時，可以先從交易所選一批。":
            $"船上 {lot.Aboard}　棧內 {lot.Stored}"+(lot.Reserved>0?$"　真帳保留 {lot.Reserved}":"");
        macauLess.Disabled=depotQuantity<=1;macauMore.Disabled=depotQuantity>=largest;
        macauSize.Text=$"{depotQuantity} 件";
        macauPlace.Disabled=canPlace<depotQuantity||book.Cash<fee;
        macauPlace.Text=$"寄放 {depotQuantity} 件｜{Money(fee)} 銀";
        macauTake.Disabled=canTake<depotQuantity;
        macauTake.Text=$"取回 {depotQuantity} 件｜不用再付";
        macauHint.Text=depotFeedback!=""?depotFeedback:
            $"寄放每件 {Money(FreeVoyage.MacauStoreUnitCents)} 銀，不耗時。貨不參加原港買賣，也不會自己回船。";
    }
}
