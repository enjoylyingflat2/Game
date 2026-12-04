using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private VBoxContainer riverJournal=null!,riverRoom=null!;
    private Label riverNote=null!,riverLead=null!,riverNearQuote=null!,riverFarQuote=null!;
    private Container riverChoices=null!;
    private Button riverNear=null!,riverFar=null!,riverMark=null!,riverShop=null!,riverDrop=null!;
    private string riverHintPort="";

    void AddRiverJournal()
    {
        riverJournal=Col(journal);
        riverNote=Line(riverJournal,"",15,Gold);
        var action=Row(riverJournal);
        riverMark=Act(action,"RiverMark","標在海圖",()=>{
            if(riverHintPort.Length>0)Select(riverHintPort);
        });
        riverShop=Act(action,"RiverShop","看要裝的貨",()=>{
            if(Game.Status.Port!="hoian"||Game.RiverLedger is not {Phase:"active"} book)return;
            int need=FreeVoyage.RiverLot-book.Loaded-book.Sold;
            if(need<=0)return;
            good=book.Good;quantity.Value=need;Page("market");
        });
        riverDrop=Act(action,"RiverDrop","放下約定",()=>RiverAction("drop"));
        riverJournal.Hide();
    }

    void AddRiverRoom()
    {
        riverRoom=Col(tavernPeople);
        tavernPeople.MoveChild(riverRoom,0);
        Line(riverRoom,"一張真帳",19,Gold);
        riverLead=Line(riverRoom,"",15,Ivory);
        riverChoices=Col(riverRoom);
        riverNear=Act(riverChoices,"RiverNear","",()=>RiverAction("near"));
        riverNearQuote=Line(riverChoices,"",13,Muted);
        riverFar=Act(riverChoices,"RiverFar","",()=>RiverAction("far"));
        riverFarQuote=Line(riverChoices,"",13,Muted);
        riverRoom.Hide();
    }

    static string RiverQuote(FreeRiverRoute route)
    {
        string local=route.AskCents is long cost?$"三件貨 {Money(cost)}":"本地三件尚不能買";
        string abroad=route.BidCents is int ask?$"{route.PaperDate}・{route.PaperSource} 曾報每件 {Money(ask)}，抵達約舊 {route.AgeAtArrival} 日":"手上沒有這港的收貨價";
        return $"約 {route.Days} 日｜{local}；餘五日另備糧 {Money(route.FoodCents)}。\n{abroad}。";
    }

    void RefreshRiver()
    {
        var book=Game.RiverLedger;
        string here=Game.Status.Port;
        string phase=book?.Phase??"";
        SetMeta("river_ledger_phase",phase);
        riverJournal.Visible=phase is "hint" or "active" or "finished";
        riverRoom.Visible=book!=null&&here=="hoian";
        if(book==null)return;
        riverChoices.Visible=phase=="pitch";
        riverDrop.Visible=phase=="active"&&here.Length>0;
        riverShop.Visible=phase=="active"&&here=="hoian"&&book.Sold+book.Loaded<FreeVoyage.RiverLot;
        string target=phase=="hint"||phase=="active"&&book.Sold+book.Loaded<FreeVoyage.RiverLot?"hoian":
            phase=="active"?book.Port:"";
        riverHintPort=target;
        riverMark.Visible=target.Length>0&&target!=here;
        riverMark.Text=target.Length>0?"海圖標記 "+Game.PortName(target):"";
        riverNote.Text=phase switch
        {
            "hint"=>"會安河埠茶肆｜阮氏蓮想看一張由你走完的買賣帳。",
            "active"=>$"會安真帳｜{book.GoodName} {book.Loaded} 件在船、{book.Sold}/{FreeVoyage.RiverLot} 已交。交貨港：{book.PortName}。",
            "finished"=>$"會安真帳已完成｜分攤貨款 {Money(book.PaidCents)}、實收 {Money(book.ReceivedCents)}（未扣船糧）。",
            _=>""
        };
        riverLead.Text=phase switch
        {
            "pitch"=>"阮氏蓮：「選一條，從這裡裝三件，到港照市價賣。無交期，也不另發銀。」",
            "active"=>"阮氏蓮：「我只收船走過的真帳。不到那個港也沒關係，貨仍是你的。」",
            "finished"=>"阮氏蓮：「我把你的數字寫進櫃上的帳。往後別人問路，我會說這一班是怎麼走的。」",
            _=>""
        };
        if(phase!="pitch")return;
        var a=book.Routes[0];var b=book.Routes[1];
        riverNear.Text=$"{a.GoodName} → {a.PortName}";riverFar.Text=$"{b.GoodName} → {b.PortName}";
        riverNearQuote.Text=RiverQuote(a);riverFarQuote.Text=RiverQuote(b);
    }

    void RiverAction(string action)
    {
        if(!Game.RiverLedgerAction(action))return;
        ShowEvent();Refresh();DeskTop();
    }
}
