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
    private Texture2D? deckFairArt,deckFogArt;
    private ShaderMaterial? deckWater;
    private double deckClock;
    private int fogUntilDay=-1;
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
        const string fogArt="res://Art/Ui/sailing-deck-fog-b.webp";
        deckFairArt=ResourceLoader.Exists(image)?GD.Load<Texture2D>(image):null;
        deckFogArt=ResourceLoader.Exists(fogArt)?GD.Load<Texture2D>(fogArt):null;
        deckPicture=new TextureRect{
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            Name="DeckPainting",MouseFilter=MouseFilterEnum.Ignore,Texture=deckFairArt
        };
        const string shoreShader="res://Art/Ui/deck-water-motion.gdshader";
        if(ResourceLoader.Exists(shoreShader)&&GD.Load<Shader>(shoreShader) is {} shader)
        {
            deckWater=new ShaderMaterial {Shader=shader};
            deckPicture.Material=deckWater;
        }
        deckStage.AddChild(deckPicture);
        deckPicture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var chip=new PanelContainer{MouseFilter=MouseFilterEnum.Ignore};
        chip.AddThemeStyleboxOverride("panel",Box(new Color("#233e35e9"),new Color("#c4aa75"),13,6));
        deckStage.AddChild(chip);
        chip.AnchorTop=chip.AnchorBottom=1;
        chip.OffsetLeft=13;chip.OffsetRight=399;chip.OffsetTop=-54;chip.OffsetBottom=-12;
        deckCompass=Line(chip,"",16,Cream,false);
        AddHelm(deckStage);
        AddFullSail(deckStage);
        deckStage.Hide();
        SetMeta("deck_art_ready",deckPicture.Texture!=null);
    }

    void ToggleDeck()
    {
        if(!Game.AtSea||surveyShowing||deckFairArt==null)return;
        CloseHelm(true);
        deckOpen=!deckOpen;
        picker.Close();
        Refresh();
    }

    void RefreshDeck(bool inHarbor)
    {
        if(!Game.AtSea)deckOpen=false;
        deckSwitch.Visible=Game.AtSea&&deckFairArt!=null;
        deckSwitch.Disabled=Game.TideChoice!=null||surveyShowing;
        deckSwitch.Text=deckOpen?"海圖 [K]":"甲板 [K]";
        deckStage.Visible=deckOpen&&Game.AtSea;
        int day=Game.Status.Day;
        if(!Game.AtSea)fogUntilDay=-1;
        else if(Game.TideChoice!=null)fogUntilDay=day+1;
        bool fog=Game.AtSea&&day<fogUntilDay&&deckFogArt!=null;
        if(deckStage.Visible)
        {
            deckSeason=Game.Status.Season;
            deckPicture.Texture=fog?deckFogArt:deckFairArt;
        }
        SetMeta("deck_fog_visible",deckStage.Visible&&fog);
        chart.Visible=!inHarbor&&!deckStage.Visible;
        SetMeta("deck_active",deckStage.Visible);
    }

    void DrawDeckMotion()
    {
        if(!deckStage.Visible)return;
        deckWater?.SetShaderParameter("sway_clock",(float)(deckClock%2048));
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
