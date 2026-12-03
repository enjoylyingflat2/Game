namespace Voyage.Core;

public sealed record FreeNorthChart(string Phase,string Words,bool CanLeave,bool CanCarry,bool CanRelay);

public sealed partial class FreeVoyage
{
    private string northChartState="";
    private int northChartDay=-1;
    public string NorthChartProgress=>northChartState;

    public FreeNorthChart? NorthChart
    {
        get
        {
            string here=world.State.Ships[Player].Port;
            bool north=here=="nagasaki",home=here=="yuegang";
            if(!north&&(!home||northChartState is "" or "kept"))return null;
            if(northChartState=="kept")
                return new("kept","我把你畫的那道紅環留給學徒。她問誰去過，我會說你的船名。",false,false,false);
            if(northChartState=="returned")
                return new("returned",home?"我收到了兩筆潮色。下班那艘船也會在這裡看到，不必認得我們。":
                    "聽說月港已把潮冊展出。有別的船長認得那兩道岸影了。",false,false,false);
            if(northChartState=="carried")
                return new("carried",home?"紙背是岩瀨源的字。我把它晾在窗邊，等下一個出海的人自己看。":
                    "潮冊放你船上，不必為它趕潮。有回月港再交給照汐就成。",false,false,home);
            bool haveReef=surveyed.Any(m=>m.Spot.Id=="white-reef");
            bool haveGate=surveyed.Any(m=>m.Spot.Id=="two-hills");
            bool both=haveReef&&haveGate;
            string line=both?"兩張是你自己看見的。要留下給學徒，或帶回月港給下一班船？":
                haveReef?"白潮礁的紅還在。若遇見雙岬的門，肯停一天，再把兩頁並在一起。":
                haveGate?"雙岬不像畫上永遠打開。若也親眼見白潮礁的紅環，我想把兩頁放一起。":
                "若你肯在海上留一日，將自己看見的岸影帶來。我不收轉手的紙。";
            return new(both?"invitation":"clue",line,both,both,false);
        }
    }

    public bool NorthChartAction(string choice)
    {
        var local=NorthChart;
        if(choice=="leave"&&local?.CanLeave==true)northChartState="kept";
        else if(choice=="carry"&&local?.CanCarry==true)northChartState="carried";
        else if(choice=="relay"&&local?.CanRelay==true)northChartState="returned";
        else return false;
        northChartDay=world.Day;
        RememberDockStep("north-chart",choice);
        Note("north-chart",choice switch {
            "leave"=>"岩瀨源把兩頁收進茶屋的木匣，留給第一次出海的學徒。",
            "carry"=>"岩瀨源把潮冊遞給你；沒有交期，順路時再帶給月港的沈照汐。",
            _=>"沈照汐把潮冊掛在望潮酒館靠窗那一面，讓下一班船也有得看。"
        });
        return true;
    }
}
