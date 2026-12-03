using System;

using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

/// <summary>Same-viewport cargo choices; never opens a Popup or a native Window.</summary>
public partial class CargoPickerOverlay : Control
{
    readonly VBoxContainer content=new();
    readonly PanelContainer panel=new();
    Button? anchor;
    Button[] options=[];
    Action<string>? choose;

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Stop;
        ZIndex=20;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat{
            BgColor=new Color("#f3e9d2"), BorderColor=new Color("#948164"),
            BorderWidthTop=1,BorderWidthBottom=1,BorderWidthLeft=1,BorderWidthRight=1,
            ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=9,ContentMarginBottom=9
        });
        panel.MouseFilter=MouseFilterEnum.Stop;
        AddChild(panel);panel.AddChild(content);
        content.AddThemeConstantOverride("separation",3);
        Resized+=Place;
        Hide();
    }

    public void Open(Button opener,FreeCargoChoice[] lookup,string selected,bool intelligence,Action<string> onChosen)
    {
        anchor=opener;
        choose=onChosen;
        foreach(var old in content.GetChildren()){content.RemoveChild(old);old.QueueFree();}
        options=new Button[lookup.Length];
        string tag=intelligence?"Report":"Market";
        string scope=intelligence?"report":"market";
        int first=0;
        for(int i=0;i<lookup.Length;i++)
        {
            var item=lookup[i];
            bool current=item.Id==selected;
            var illustration=CargoIllustrations.Load(item.Id);
            var button=new Button {
                Name=tag+"Choice"+i,
                Text=(illustration==null?(current?"●  ":"     "):"")+item.Name+(intelligence?$"    船上 {item.Held}":""),
                CustomMinimumSize=new Vector2(185,31),
                Alignment=HorizontalAlignment.Left,
                MouseDefaultCursorShape=CursorShape.PointingHand
            };
            CargoIllustrations.Set(button,illustration,28);
            button.AddThemeFontSizeOverride("font_size",16);
            button.AddThemeColorOverride("font_color",new Color(current?"#73462e":"#233e35"));
            button.AddThemeColorOverride("font_hover_color",new Color("#233e35"));
            button.AddThemeColorOverride("font_focus_color",new Color("#233e35"));
            button.AddThemeStyleboxOverride("normal",ChoiceBox(current?"#eed7ad":i%2==0?"#eee3cb":"#e8ddc2",current));
            button.AddThemeStyleboxOverride("hover",ChoiceBox("#fff0cc"));
            button.AddThemeStyleboxOverride("pressed",ChoiceBox("#d7c19c"));
            if(current)first=i;
            button.Pressed+=()=>{
                var callback=choose;
                Close();
                callback?.Invoke(item.Id);
                ExportInputTrace.Pick(scope,item.Id);
            };
            content.AddChild(button);
            options[i]=button;
        }
        for(int i=0;i<options.Length;i++)
        {
            var button=options[i];
            var prev=button.GetPathTo(options[(i+options.Length-1)%options.Length]);
            var next=button.GetPathTo(options[(i+1)%options.Length]);
            button.FocusPrevious=prev;button.FocusNeighborTop=prev;
            button.FocusNext=next;button.FocusNeighborBottom=next;
        }
        Show();
        Place();
        Callable.From(Place).CallDeferred();
        if(options.Length>0)options[first].GrabFocus();
        ExportInputTrace.Hits(this,options);
    }

    static StyleBoxFlat ChoiceBox(string fill,bool current=false)=>new(){BgColor=new Color(fill),
        BorderColor=new Color("#a96247"),BorderWidthLeft=current?2:0,
        CornerRadiusTopLeft=4,CornerRadiusTopRight=4,CornerRadiusBottomLeft=4,CornerRadiusBottomRight=4,
        ContentMarginLeft=8,ContentMarginRight=7,ContentMarginTop=3,ContentMarginBottom=3};

    public void Close()
    {
        if(!Visible)return;
        Hide();
        choose=null;
        if(IsInstanceValid(anchor)&&anchor!.IsVisibleInTree()&&!anchor.Disabled)anchor.GrabFocus();
        anchor=null;
    }

    void Place()
    {
        if(!Visible||anchor is null||!IsInstanceValid(anchor))return;
        var rect=anchor.GetGlobalRect();
        var minimum=panel.GetCombinedMinimumSize();
        panel.Size=new Vector2(Math.Max(rect.Size.X,minimum.X),minimum.Y);
        var start=rect.Position-GlobalPosition;
        float y=start.Y+rect.Size.Y+3;
        if(y+panel.Size.Y>Size.Y-6)y=start.Y-panel.Size.Y-3;
        panel.Position=new Vector2(Math.Clamp(start.X,6,Math.Max(6,Size.X-panel.Size.X-6)),
            Math.Clamp(y,6,Math.Max(6,Size.Y-panel.Size.Y-6)));
    }

    public override void _GuiInput(InputEvent e)
    {
        // The transparent overlay consumes only outside clicks; each choice is a normal Button.
        if(e is InputEventMouseButton { ButtonIndex:MouseButton.Left, Pressed:true })
        {
            Close();
            AcceptEvent();
        }
    }
}
