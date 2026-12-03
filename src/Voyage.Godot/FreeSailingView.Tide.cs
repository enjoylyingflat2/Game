using Godot;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Control tideOverlay=null!;
    private Label tideTerms=null!,tideJournal=null!;
    private TextureRect tideThumbnail=null!;
    private Button tidePrepare=null!,tideDirect=null!,tideShelter=null!,tideLens=null!;
    private bool showingTide;

    void AddTideJournalControls()
    {
        tidePrepare=Act(journal,"PrepareTideWatch","跟林淺準備觀風",()=>{
            if(!Game.PrepareTideWatch())return;
            ShowEvent();Refresh();
        });
        tidePrepare.TooltipText="自選一次霧潮試航。帶貨出海時，得決定護貨或守期。";
        tideJournal=Line(journal,"",14,Muted);
    }

    void AddTideOverlay(Control middle)
    {
        tideOverlay=new Control{Name="TideChoiceOverlay",MouseFilter=MouseFilterEnum.Stop};
        middle.AddChild(tideOverlay);
        tideOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var wash=new ColorRect{Color=new Color("#203a35a0"),MouseFilter=MouseFilterEnum.Ignore};
        tideOverlay.AddChild(wash);
        wash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center=new CenterContainer{MouseFilter=MouseFilterEnum.Ignore};
        tideOverlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var card=new PanelContainer{CustomMinimumSize=new Vector2(518,0)};
        card.AddThemeStyleboxOverride("panel",Box(new Color("#f3e9cf"),new Color("#a48963"),18,14));
        center.AddChild(card);
        var content=Col(card);
        const string art="res://Art/Ui/fog-watch-b.webp";
        var picture=tideThumbnail=new TextureRect{Name="FogTideWatercolor",CustomMinimumSize=new Vector2(482,181),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,MouseFilter=MouseFilterEnum.Ignore};
        if(ResourceLoader.Exists(art))picture.Texture=GD.Load<Texture2D>(art);
        content.AddChild(picture);
        picture.Visible=picture.Texture!=null;
        SetMeta("tide_art_ready",picture.Texture!=null);
        var heading=Row(content);
        var byline=Line(heading,"航海札記  /  林淺",13,Muted,false);
        byline.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        tideLens=Act(heading,"TideDeckView","看海霧 [K]",ToggleDeck);
        tideLens.FocusMode=FocusModeEnum.None;
        Line(content,"霧潮逼近",29,Gold);
        tideTerms=Line(content,"",16,Ivory);
        var actions=Row(content);
        tideDirect=Act(actions,"TideDirect","",()=>ResolveTide("direct"));
        tideShelter=Act(actions,"TideShelter","",()=>ResolveTide("shelter"));
        tideDirect.SizeFlagsHorizontal=tideShelter.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        tideDirect.FocusMode=tideShelter.FocusMode=FocusModeEnum.None;
        tideOverlay.Hide();
    }

    void RefreshTide()
    {
        tidePrepare.Visible=Game.CanPrepareTide;
        tideJournal.Text=Game.TidePhase switch
        {
            "prepared"=>"林淺在等適合試航的水路。",
            "direct"=>"霧潮札記：照航，清掉一件進水貨。",
            "shelter"=>"霧潮札記：先靠避風港，貨都在。",
            _=>""
        };
        tideJournal.Visible=tideJournal.Text.Length>0;
        SetMeta("tide_phase",Game.TidePhase);
        if(Game.TideChoice is not {} scene)
        {
            showingTide=false;
            tideOverlay.Hide();
            return;
        }
        if(!showingTide)
        {
            showingTide=true;
            GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        }
        var due=scene.DueDate!=null?$"\n船單：{scene.DueDate} 截止（還有 {scene.DueDays} 日）。":"";
        tideTerms.Text=$"原定{scene.CourseName}還有 {scene.DirectDays} 日，照航要清掉一件{scene.WetGoodName}。\n"+
            $"先靠{scene.ShelterName} {scene.ShelterDays} 日，保住全艙；再續原路另需約 {scene.OnwardDays} 日。"+due;
        tideLens.Visible=deckFogArt!=null&&deckFairArt!=null;
        tideThumbnail.Visible=tideThumbnail.Texture!=null&&(!deckOpen||!tideLens.Visible);
        tideLens.Text=deckOpen?"看海圖 [K]":"看海霧 [K]";
        tideDirect.Text="照航・捨 1 件 [1]";
        tideShelter.Text=$"先靠{scene.ShelterName}・留貨 [2]";
        tideOverlay.Show();
    }

    void ResolveTide(string choice)
    {
        if(!Game.FinishTideWatch(choice))return;
        phase=0;paused=false;
        ShowEvent();Refresh();
    }
}
