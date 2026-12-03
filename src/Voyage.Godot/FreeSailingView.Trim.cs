using Godot;

namespace Voyage.Presentation;

public partial class FreeSailingView
{
    private Button trimDeck=null!;

    void AddFullSail(Control deck)
    {
        trimDeck=StyleAction("DeckTrim","借風 [U]",UseFullSail);
        deck.AddChild(trimDeck);
        trimDeck.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        trimDeck.OffsetLeft=-306;trimDeck.OffsetRight=-166;trimDeck.OffsetTop=-50;trimDeck.OffsetBottom=-13;
        trimDeck.Hide();
    }

    void RefreshFullSail()
    {
        var data=Game.SailTrim;
        trimDeck.Visible=deckStage.Visible&&!helmOpen&&Game.TideChoice==null&&!surveyShowing;
        trimDeck.Disabled=!data.Available;
        trimDeck.Text=data.Available?(Game.SailUsesLeft>1?$"借風 ×{Game.SailUsesLeft} [U]":"借風快航 [U]"):"借風 [U]";
        trimDeck.TooltipText=data.Available
            ?$"{data.Reason} 這趟可借風 {Game.SailUsesLeft} 次；行後餘 {data.AfterRemaining} 日航程、{data.AfterSupplies} 日糧。":data.Reason;
        SetMeta("full_sail_ready",trimDeck.Visible&&data.Available);
    }

    void UseFullSail()
    {
        if(!trimDeck.IsVisibleInTree()||trimDeck.Disabled||!Game.PressFullSail())return;
        phase=0;paused=true;
        ShowEvent();Refresh();
        if(Game.LastEvent?.Kind=="press-sail")
            notice.Text="順風快航｜走兩日航程、耗三日船糧";
    }
}
