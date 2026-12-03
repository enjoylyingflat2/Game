using System;
using System.Linq;
using Godot;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private static readonly string[] DeckBearings=["北","東北","東","東南","南","西南","西","西北"];
    private Button deckSwitch=null!;
    private Control deckStage=null!;
    private TextureRect deckPicture=null!;
    private Label deckCompass=null!;
    private bool deckOpen;
    private string deckSeason="";

    void AddDeckSwitch(HBoxContainer top)
    {
        deckSwitch=Act(top,"DeckSwitch","甲板 [K]",ToggleDeck);
        deckSwitch.Hide();
    }

    void AddDeckStage(Control target)
    {
        deckStage=new Control{Name="VoyageDeck",ClipContents=true,MouseFilter=MouseFilterEnum.Ignore};
        target.AddChild(deckStage);
        deckStage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        const string image="res://Art/Ui/sailing-deck-b.webp";
        deckPicture=new TextureRect{
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=MouseFilterEnum.Ignore,Texture=ResourceLoader.Exists(image)?GD.Load<Texture2D>(image):null
        };
        deckStage.AddChild(deckPicture);
        deckPicture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var chip=new PanelContainer{MouseFilter=MouseFilterEnum.Ignore};
        chip.AddThemeStyleboxOverride("panel",Box(new Color("#233e35e9"),new Color("#c4aa75"),13,6));
        deckStage.AddChild(chip);
        chip.AnchorTop=chip.AnchorBottom=1;
        chip.OffsetLeft=13;chip.OffsetRight=399;chip.OffsetTop=-54;chip.OffsetBottom=-12;
        deckCompass=Line(chip,"",16,Cream,false);
        deckStage.Hide();
        SetMeta("deck_art_ready",deckPicture.Texture!=null);
    }

    void ToggleDeck()
    {
        if(!Game.AtSea||Game.TideChoice!=null||surveyShowing||deckPicture.Texture==null)return;
        deckOpen=!deckOpen;
        picker.Close();
        Refresh();
    }

    void RefreshDeck(bool inHarbor)
    {
        if(!Game.AtSea)deckOpen=false;
        deckSwitch.Visible=Game.AtSea&&deckPicture.Texture!=null;
        deckSwitch.Disabled=Game.TideChoice!=null||surveyShowing;
        deckSwitch.Text=deckOpen?"海圖 [K]":"甲板 [K]";
        deckStage.Visible=deckOpen&&Game.AtSea;
        if(deckStage.Visible)deckSeason=Game.Status.Season;
        chart.Visible=!inHarbor&&!deckStage.Visible;
        SetMeta("deck_active",deckStage.Visible);
    }

    void DrawDeckMotion()
    {
        if(!deckStage.Visible)return;
        var self=ships.FirstOrDefault(x=>x.Player);
        if(self==null)return;
        double step=2*Math.PI*phase;
        float dx=(float)Math.Sin(step+Math.PI*self.HeadingDegrees/180)*5,
            dy=(float)Math.Sin(step*2+0.8)*3;
        deckPicture.OffsetLeft=-13+dx;deckPicture.OffsetRight=13+dx;
        deckPicture.OffsetTop=-13+dy;deckPicture.OffsetBottom=13+dy;
        int index=(int)Math.Floor((((self.HeadingDegrees%360)+360+22.5)%360)/45);
        var readout=$"海信號　{DeckBearings[index]}向　／　{deckSeason}";
        if(deckCompass.Text!=readout)deckCompass.Text=readout;
    }
}
