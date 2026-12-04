using Godot;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private VBoxContainer northernCorner=null!;
    private Label northernWords=null!,northernJournal=null!;
    private Button leaveNorthern=null!,carryNorthern=null!,relayNorthern=null!;

    void AddNorthChartJournal()
    {
        northernJournal=Line(journal,"潮冊在船上。順路時，帶給月港望潮酒館的沈照汐。沒有交期。",14,Muted);
        northernJournal.Hide();
    }

    void AddNorthChartTavern()
    {
        northernCorner=Col(tavernPeople);
        Line(northernCorner,"兩筆潮色",18,Gold);
        northernWords=Line(northernCorner,"",15,Ivory);
        var buttons=Row(northernCorner);
        leaveNorthern=Act(buttons,"LeaveNorthChart","留給茶屋學徒",()=>FinishNorthChart("leave"));
        carryNorthern=Act(buttons,"CarryNorthChart","帶回月港",()=>FinishNorthChart("carry"));
        relayNorthern=Act(buttons,"ShowNorthChart","把潮冊交給沈照汐",()=>FinishNorthChart("relay"));
        northernCorner.Hide();
    }

    void RefreshNorthChart()
    {
        northernJournal.Visible=Game.NorthChartProgress=="carried";
        var chapter=Game.NorthChart;
        northernCorner.Visible=chapter!=null;
        SetMeta("north_chart_phase",chapter?.Phase??"");
        if(chapter==null)return;
        northernWords.Text=chapter.Words;
        leaveNorthern.Visible=chapter.CanLeave;
        carryNorthern.Visible=chapter.CanCarry;
        relayNorthern.Visible=chapter.CanRelay;
    }

    void FinishNorthChart(string path)
    {
        if(!Game.NorthChartAction(path))return;
        ShowEvent();Refresh();
    }
}
