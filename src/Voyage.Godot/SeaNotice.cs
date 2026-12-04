using System;
using Godot;

namespace Voyage.Presentation;

/// <summary>An in-canvas note: ambient news never traps focus, time, or a pointer on the map.</summary>
public partial class SeaNotice : PanelContainer
{
    public Action Read=null!,Resume=null!;
    static readonly Color Pen=new("#29473a"), Clay=new("#815338"), Cream=new("#f7ecd2");
    Label nameLine=null!,shortLine=null!,evidenceLine=null!,saluteLine=null!;
    TextureRect portrait=null!;
    string currentPortrait="";
    bool canResume,readingPlan;
    HBoxContainer actions=null!;
    Button read=null!,resume=null!;
    Godot.Timer expire=null!;

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel",Box(Cream,new Color("#a18a63"),12,8));
        var split=new HBoxContainer{MouseFilter=MouseFilterEnum.Ignore};
        split.AddThemeConstantOverride("separation",9);AddChild(split);
        portrait=new TextureRect{Name="EncounterPortrait",CustomMinimumSize=new Vector2(62,62),
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            SizeFlagsVertical=SizeFlags.ShrinkCenter,MouseFilter=MouseFilterEnum.Ignore};
        split.AddChild(portrait);
        var column=new VBoxContainer{MouseFilter=MouseFilterEnum.Ignore,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        column.AddThemeConstantOverride("separation",4);split.AddChild(column);
        nameLine=MakeLabel(column,16,Clay);
        shortLine=MakeLabel(column,15,Pen);
        evidenceLine=MakeLabel(column,13,Clay);
        saluteLine=MakeLabel(column,13,Clay);
        // The glance panel has no automatic height from wrapped labels before layout.
        // Explicit single-line rows restore the actual headline, evidence and greeting.
        shortLine.Name="EncounterHeadline";
        evidenceLine.Name="EncounterEvidence";
        saluteLine.Name="EncounterSalute";
        shortLine.CustomMinimumSize=new Vector2(0,22);
        evidenceLine.CustomMinimumSize=new Vector2(0,19);
        saluteLine.CustomMinimumSize=new Vector2(0,19);
        actions=new HBoxContainer{MouseFilter=MouseFilterEnum.Ignore};column.AddChild(actions);
        actions.AddThemeConstantOverride("separation",6);
        read=MakeButton(actions,"EncounterRead","讀新訊 [J]",Read);
        resume=MakeButton(actions,"EncounterResume","續航 [空白]",Resume);
        expire=new Godot.Timer{OneShot=true};AddChild(expire);
        expire.Timeout+=Hide;
        Hide();
    }

    public void Display(string name,string text,bool choice,bool canRead,string evidence="",string actor="")
    {
        var face=RivalFace.Of(actor);
        if(currentPortrait!=actor){currentPortrait=actor;portrait.Texture=face?.LoadArt();}
        portrait.Visible=portrait.Texture!=null;
        nameLine.Text=face!=null?$"{face.Captain}・{name}":name;
        saluteLine.Visible=choice&&face!=null;
        saluteLine.Text=face!=null?$"「{face.Salute}」":"";
        SetMeta("encounter_portrait_id",portrait.Visible?actor:"");
        shortLine.Text=text;evidenceLine.Text=evidence;evidenceLine.Visible=evidence.Length>0;
        actions.Visible=canRead||choice;
        read.Visible=canRead;
        canResume=choice;
        resume.Visible=choice&&!readingPlan;
        expire.Stop();
        Show();
        if(!choice)expire.Start(3.5);
    }

    public void Dismiss(){expire.Stop();Hide();}
    public void ReadingPlan(bool reading)
    {
        readingPlan=reading;
        resume.Visible=canResume&&!reading;
    }

    static Label MakeLabel(Container p,int size,Color color)
    {
        var l=new Label{MouseFilter=MouseFilterEnum.Ignore,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
        l.AddThemeColorOverride("font_color",color);l.AddThemeFontSizeOverride("font_size",size);p.AddChild(l);return l;
    }

    static Button MakeButton(Container p,string id,string text,Action run)
    {
        var b=new Button{Name=id,Text=text,MouseDefaultCursorShape=CursorShape.PointingHand};
        b.AddThemeColorOverride("font_color",Pen);b.AddThemeColorOverride("font_hover_color",Pen);
        b.AddThemeColorOverride("font_focus_color",Pen);b.AddThemeFontSizeOverride("font_size",14);
        b.AddThemeStyleboxOverride("normal",Box(new Color("#e9dec2"),new Color("#bca580"),8,4));
        b.AddThemeStyleboxOverride("hover",Box(new Color("#fff0c6"),new Color("#9c7851"),8,4));
        WatercolorButton.Apply(b,false,8,4);
        b.Pressed+=run;p.AddChild(b);return b;
    }

    static StyleBoxFlat Box(Color fill,Color border,float h,float v)=>new(){
        BgColor=fill,BorderColor=border,BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,
        CornerRadiusTopLeft=4,CornerRadiusTopRight=4,CornerRadiusBottomLeft=4,CornerRadiusBottomRight=4,
        ContentMarginLeft=h,ContentMarginRight=h,ContentMarginTop=v,ContentMarginBottom=v
    };
}
