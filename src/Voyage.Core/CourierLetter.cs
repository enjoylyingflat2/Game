namespace Voyage.Core;

public sealed record FreeCourierReceipt(string Port,int Day,string Date,string Rival,string Good,string GoodName,int Units,bool Sold);
public sealed record FreeCourierLetter(string Phase,string Sender,string Recipient,string RecipientPort,string Place,string Speaker,
    string Message,string? AcceptedDate,string? DueDate,string? DeliveredDate,int? DaysLeft,int? EtaDays,
    bool CanAccept,bool CanDecline,bool CanDeliver,bool CanReturn,FreeCourierReceipt? WitnessedReceipt);

public sealed partial class FreeVoyage
{
    private const string CourierOrigin="yuegang",CourierDestination="tayouan";
    private const string CourierSender="沈照汐",CourierRecipient="林淺";
    private const int CourierReturnHarbors=6,CourierTideAllowance=2;
    private sealed record CourierBook(bool Declined=false,int? Accepted=null,int? Due=null,int? Delivered=null,
        int? Returned=null,FreeCourierReceipt? Receipt=null);
    private CourierBook courierBook=new();
    // Deliberate tavern choice. With no question, old routes and old dock replays stay identical.
    private int? askedCourierDay;
    private bool CompletedHarborRound=>visits.Select(v=>v.Port).Distinct(StringComparer.Ordinal).Count()>=CourierReturnHarbors;
    public bool CanAskCourier=>world.Observe(Player).Port==CourierOrigin&&ports.ContainsKey(CourierDestination)&&
        askedCourierDay==null&&!CompletedHarborRound&&!courierBook.Declined&&courierBook.Accepted==null;

    // Implement this hook in free-sailing persistence when the two isolated slices are combined.
    // The corresponding checkpoint must also cover courierBook to reject lost or skipped replay phase.
    partial void RecordCourierChoice(string action);

    public FreeCourierLetter? CourierLetter
    {
        get
        {
            var self=world.Observe(Player);string here=self.Port;
            bool atSender=here==CourierOrigin,atRecipient=here==CourierDestination;
            var book=courierBook;bool offered=atSender&&ports.ContainsKey(CourierDestination)&&
                (CompletedHarborRound||askedCourierDay!=null);
            if(book.Accepted==null&&!book.Declined&&!offered)return null;
            string phase=book.Returned.HasValue?"returned":book.Delivered.HasValue?"delivered":
                book.Due is int deadline&&world.Day>deadline?"expired":book.Accepted.HasValue?"sealed":
                book.Declined?"declined":"invitation";
            int? due=book.Due;
            if(offered&&!due.HasValue)due=world.Day+world.TravelDays(CourierOrigin,CourierDestination)+CourierTideAllowance;
            int? eta=here switch { CourierDestination=>0, CourierOrigin=>world.TravelDays(CourierOrigin,CourierDestination),
                _ when self.Port==""=>world.RedirectDays(Player,CourierDestination),
                _=>world.TravelDays(here,CourierDestination) };
            string speaker=atSender?CourierSender:atRecipient&&book.Accepted.HasValue?CourierRecipient:"";
            string message=phase switch {
                "invitation"=>askedCourierDay!=null?"你若往大員，替我問林淺還記得那場潮嗎？她見信就懂，不必改你的航路。":"你都走遍這片海了。若往大員，替我把信給秤手林淺；封口不用拆。你不順路也無妨。",
                "declined"=>atSender?"沒事，你先辦自己的事。如果哪天順路，我再把信交給你。":"你沒接這封信。",
                "sealed"=>atRecipient?"我是林淺。照汐怎麼還用那個老結？把信遞給我吧。":
                    "印還在。把信交給大員的林淺，收信那天也算；不必為這封信耽誤一船貨。",
                "expired"=>atSender?"她原說收市前等信，現在早過了。不用折回大員，這事我改日再提。":
                    atRecipient?"過了約好的日子，我已把那一班刻度簿交出去了。這封不必再跑一趟。":"收信日期已過，不必再折往大員。",
                "delivered"=>atSender?"林淺可還把那顆秤鹿皮的舊砣拴在袖口？若捎了口信，我聽。":
                    "她還欠我一場從清早坐到天黑的潮。你若還回月港，就替我告訴她：下次她選日子。",
                _=>atSender?"她肯把日子留給我了？我記得，這封信是你替我們送的。":"回話已捎到。"
            };
            return new(phase,CourierSender,CourierRecipient,CourierDestination,here,speaker,message,Date(book.Accepted),
                Date(due),Date(book.Delivered),due-world.Day,eta,
                offered&&book.Accepted==null,offered&&!book.Declined&&book.Accepted==null,
                atRecipient&&phase=="sealed",atSender&&phase=="delivered",book.Receipt);
        }
    }

    private string? Date(int? day)=>day is int d?OfferDate(d):null;

    /// <summary>Explicit person-driven interaction. Querying a letter never advances time or changes route.</summary>
    public bool CourierLetterAction(string action)
    {
        if(action=="ask-route")
        {
            if(!CanAskCourier)return false;
            RecordCourierChoice(action);
            askedCourierDay=world.Day;
            Note("letter","沈照汐從袖中取出未交的信。若你剛好去大員，再決定收不收。");
            return true;
        }
        RecordCourierChoice(action);
        if(CourierLetter is not {} letter)return false;
        switch(action)
        {
            case "accept" when letter.CanAccept:
                int closing=world.Day+world.TravelDays(CourierOrigin,CourierDestination)+CourierTideAllowance;
                courierBook=new(Accepted:world.Day,Due:closing);
                Note("letter",$"沈照汐把信交到你手上。請在 {OfferDate(closing)} 前（含當日）到大員找林淺。");
                return true;
            case "decline" when letter.CanDecline:
                courierBook=new(Declined:true);
                Note("letter","沈照汐把信收回袖裡。你的航程照舊。");
                return true;
            case "deliver" when letter.CanDeliver:
                var receipt=FindCourierReceipt();
                courierBook=courierBook with { Delivered=world.Day,Receipt=receipt };
                Note("letter","林淺接了信，笑說下次讓她挑日子。"+(receipt is {} seen
                    ?$"她順手指給你看大員的舊成交：{seen.Date}，{seen.Rival}{(seen.Sold?"賣出":"買進")}{seen.GoodName} {seen.Units} 件。"
                    :"這幾天的成交牌上沒有她能指認的新紀錄。"));
                return true;
            case "return" when letter.CanReturn:
                courierBook=courierBook with { Returned=world.Day };
                Note("letter","沈照汐聽完笑了。你想起林淺說的那場潮：她們會自己約日子。");
                return true;
            case "talk" when letter.Speaker.Length>0:
                Note("letter",letter.Message);
                return true;
            default:return false;
        }
    }

    private FreeCourierReceipt? FindCourierReceipt()
    {
        var player=world.Observe(Player);
        if(player.Port!=CourierDestination)return null;
        var actual=world.Ledger.Reverse().Where(x=>x.Port==CourierDestination&&x.Day>=world.Day-4&&
            (x.Kind is "buy" or "sell")&&catalog.Companies.Any(c=>c.Id==x.Actor))
            .OrderByDescending(x=>player.Cargo.GetValueOrDefault(x.Target)>0).FirstOrDefault();
        return actual==null?null:new(CourierDestination,actual.Day,OfferDate(actual.Day),Name(actual.Actor),
            actual.Target,CargoName(actual.Target),actual.Units,actual.Kind=="sell");
    }
}
