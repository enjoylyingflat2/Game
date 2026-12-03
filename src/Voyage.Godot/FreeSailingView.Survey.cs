using System.Collections.Generic;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Button surveyButton=null!;
    private Label surveyTitle=null!,surveyStory=null!,surveyJournal=null!,surveyTally=null!;
    private VBoxContainer surveyMemoShelf=null!;
    private readonly HashSet<string> memoirButtons=new();
    private TextureRect surveyPainting=null!;
    private Control surveyOverlay=null!;
    private bool surveyShowing,watchForSurvey;

    void AddSurveyJournal()
    {
        surveyJournal=Line(journal,"",14,Gold);
        surveyMemoShelf=Col(journal);
        surveyMemoShelf.Hide();
        surveyJournal.Hide();
    }

    void AddSurveyView(Control middle)
    {
        var lead=new VBoxContainer{MouseFilter=MouseFilterEnum.Ignore};
        middle.AddChild(lead);
        lead.AnchorTop=lead.AnchorBottom=1;
        lead.OffsetLeft=12;lead.OffsetTop=-105;
        surveyButton=Act(lead,"SurveyWatch","瞭望 [V]",ToggleSurveyWatch);
        surveyButton.TooltipText="用一日船糧，實際原地多留一天。不做也可繼續。";
        surveyButton.Hide();

        surveyOverlay=new Control{Name="SurveyOverlay",MouseFilter=MouseFilterEnum.Stop};
        middle.AddChild(surveyOverlay);
        surveyOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var wash=new ColorRect{Color=new Color("#253a33bc"),MouseFilter=MouseFilterEnum.Ignore};
        surveyOverlay.AddChild(wash);wash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center=new CenterContainer{MouseFilter=MouseFilterEnum.Ignore};
        surveyOverlay.AddChild(center);center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var card=new PanelContainer{CustomMinimumSize=new Vector2(455,0)};
        card.AddThemeStyleboxOverride("panel",Box(Paper,Gold,18,12));
        center.AddChild(card);
        var content=Col(card);
        surveyTally=Line(content,"",13,Muted);
        surveyTitle=Line(content,"",26,Gold);
        surveyPainting=new TextureRect{Name="SurveyPainting",CustomMinimumSize=new Vector2(414,244),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=MouseFilterEnum.Ignore};
        content.AddChild(surveyPainting);
        surveyStory=Line(content,"",16,Ivory);
        Act(content,"SurveyBack","收好海圖 [Esc]",CloseSurvey).FocusMode=FocusModeEnum.None;
        surveyOverlay.Hide();
    }

    static string SurveyArtPath(string id)=>"res://Art/Survey/"+id+"-b.webp";

    void RefreshSurvey()
    {
        var nearby=Game.VisibleSurvey;
        if(!Game.AtSea)watchForSurvey=false;
        if(nearby!=null&&watchForSurvey)
        {
            // Only a player who asked to look is stopped, once for that explicit request.
            watchForSurvey=false;paused=true;phase=0;
            if(Game.LastEncounter?.NeedsDecision!=true)notice.Text="看見岸影 · 可花一天停看";
        }
        surveyButton.Visible=Game.AtSea&&!surveyShowing&&Game.TideChoice==null;
        surveyButton.Text=nearby!=null?"岸影可辨・停看一天 [V]":watchForSurvey?"瞭望中・取消 [V]":"瞭望 [V]";
        surveyButton.TooltipText=nearby!=null?"實際原地多留一天、扣一日船糧；也可直接走。":
            "主動瞭望。看見適合停看的岸影，會先停下來讓你決定。";
        surveyJournal.Visible=Game.Surveyed.Count>0;
        surveyJournal.Text=Game.Surveyed.Count>0?"海圖添記｜"+string.Join("、",System.Linq.Enumerable.Select(Game.Surveyed,x=>x.Spot.Name)):"";
        surveyMemoShelf.Visible=Game.Surveyed.Count>0;
        foreach(var record in Game.Surveyed)
            if(memoirButtons.Add(record.Spot.Id))
                Act(surveyMemoShelf,"SurveyMemo_"+record.Spot.Id,"重看 "+record.Spot.Name,()=>ReadSurveyMemo(record));
        SetMeta("survey_count",Game.Surveyed.Count);SetMeta("survey_available",nearby?.Id??"");
    }

    void ToggleSurveyWatch()
    {
        if(!Game.AtSea||surveyShowing||Game.TideChoice!=null)return;
        if(Game.VisibleSurvey!=null){TakeSurvey();return;}
        watchForSurvey=!watchForSurvey;
        Refresh();
    }

    void TakeSurvey()
    {
        if(surveyShowing||Game.VisibleSurvey is not {} spot||!Game.SurveyWhileAfloat(spot.Id))return;
        phase=0;paused=true;picker.Close();
        ShowEvent();
        ShowSurveyPage(spot,false);
    }

    void ReadSurveyMemo(FreeSurveyMark entry)
    {
        if(surveyShowing||Game.TideChoice!=null)return;
        paused=true;phase=0;picker.Close();
        ShowSurveyPage(entry.Spot,true);
    }

    void ShowSurveyPage(FreeSurveySpot spot,bool oldPage)
    {
        surveyTally.Text=oldPage?"航簿舊頁  /  重看不耗時":"海圖添記  /  +1 日　−1 船糧";
        SetMeta("survey_read_only",oldPage);
        surveyTitle.Text=spot.Name;surveyStory.Text=spot.Story;
        string path=SurveyArtPath(spot.Id);
        surveyPainting.Texture=ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
        surveyPainting.Visible=surveyPainting.Texture!=null;
        SetMeta("survey_art_ready",surveyPainting.Visible);
        surveyShowing=true;surveyOverlay.Show();Refresh();
    }

    void CloseSurvey()
    {
        surveyShowing=false;surveyOverlay.Hide();Refresh();
    }
}
