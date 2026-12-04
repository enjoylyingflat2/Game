using System;
using Godot;

namespace Voyage.Presentation;

/// <summary>Brief, click-through feedback; touches neither the clock nor the rules.</summary>
public partial class VoyageFeel : PanelContainer
{
    const string Preferences="user://voyage-feedback.cfg";
    static readonly Color Parchment=new("#f4e7c7"), Copper=new("#9b694b"), Ink=new("#243d35");
    static readonly Color Credit=new("#274c41"), Debit=new("#793d2b");
    AudioStreamPlayer player=null!;
    Button toggle=null!;
    Label headline=null!, amount=null!;
    Tween? animation;
    AudioStreamWav leave=null!, berth=null!, transaction=null!;
    bool enabled=true;

    public void BindSoundToggle(Button button)
    {
        toggle=button;
        var cfg=new ConfigFile();
        if(cfg.Load(Preferences)==Error.Ok)
        {
            Variant value=cfg.GetValue("feedback","sound",true);
            if(value.VariantType==Variant.Type.Bool) enabled=(bool)value;
        }
        LabelSound();
        toggle.Pressed+=()=>{
            enabled=!enabled;
            if(!enabled)player.Stop();
            LabelSound();
            cfg.SetValue("feedback","sound",enabled);
            if(cfg.Save(Preferences)!=Error.Ok)
                GD.PushWarning("無法保存音效偏好，本次仍可開關。");
        };
    }

    void LabelSound()
    {
        toggle.Text=enabled?"音效":"靜音";
        toggle.TooltipText=enabled?"關閉航行提示音":"開啟航行提示音";
        toggle.SetMeta("voyage_sound_enabled",enabled);
    }

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        var panel=new StyleBoxFlat {
            BgColor=Parchment, BorderColor=Copper, BorderWidthTop=1, BorderWidthBottom=2,
            BorderWidthLeft=1,BorderWidthRight=1,CornerRadiusBottomLeft=5,CornerRadiusBottomRight=5,
            CornerRadiusTopLeft=5,CornerRadiusTopRight=5,
            ContentMarginLeft=8,ContentMarginRight=8,ContentMarginTop=2,ContentMarginBottom=2
        };
        AddThemeStyleboxOverride("panel",panel);
        var wrap=new HBoxContainer{MouseFilter=MouseFilterEnum.Ignore};
        wrap.Alignment=BoxContainer.AlignmentMode.Center; wrap.AddThemeConstantOverride("separation",8); AddChild(wrap);
        headline=Line(wrap,15,Ink); amount=Line(wrap,15,Credit);
        player=new AudioStreamPlayer{VolumeDb=-9};AddChild(player);
        // Original procedural UI tones. Soft attacks and releases, no recorded audio or music.
        leave=Tone(.28, (0d,365d,.16), (.10,487,.18));
        berth=Tone(.42, (0d,366d,.22), (.08,306,.30), (.18,242,.24));
        transaction=Tone(.28, (0d,623d,.13), (.055,831,.16));
        Hide();
    }

    static Label Line(HBoxContainer wrap,int size,Color ink)
    {
        var label=new Label{MouseFilter=MouseFilterEnum.Ignore,HorizontalAlignment=HorizontalAlignment.Center};
        label.AddThemeFontSizeOverride("font_size",size); label.AddThemeColorOverride("font_color",ink);
        wrap.AddChild(label);return label;
    }

    public void LeftPort(string to)=>ShowCue("已起錨 · 前往 "+to,"",null,leave);
    public void Arrived(string port)=>ShowCue("已靠泊 · "+port,"",null,berth);
    public void Traded(string tag,string delta,bool received)=>ShowCue(tag,delta,received,transaction);

    void ShowCue(string title,string delta,bool? received,AudioStream sound)
    {
        animation?.Kill();
        headline.Text=title; amount.Text=delta; amount.Visible=delta.Length>0;
        amount.AddThemeColorOverride("font_color",received==false?Debit:Credit);
        SetMeta("cue_title",title); SetMeta("cue_delta",delta);
        Modulate=new Color(1,1,1,1); Show();
        animation=CreateTween();
        animation.TweenInterval(delta.Length==0?1.05:1.48);
        animation.TweenProperty(this,"modulate:a",0f,.32);
        animation.TweenCallback(Callable.From(Hide));
        if(!enabled)return;
        player.Stream=sound; player.Play();
    }

    static AudioStreamWav Tone(double seconds,params (double Start,double Hz,double Duration)[] notes)
    {
        const int sampleRate=22050;
        var data=new byte[2*(int)(seconds*sampleRate)];
        for(int i=0;i<data.Length/2;i++)
        {
            double time=i/(double)sampleRate,sample=0;
            foreach(var (start,hz,duration) in notes)
            {
                double elapsed=time-start;
                if(elapsed<0||elapsed>=duration)continue;
                double env=Math.Min(1,elapsed/.012)*Math.Pow((duration-elapsed)/duration,1.8);
                double phase=2*Math.PI*elapsed*hz;
                sample+=.16*env*(Math.Sin(phase)+.19*Math.Sin(phase*2));
            }
            int pcm=(int)(32767*Math.Clamp(sample,-.7,.7));
            data[2*i]=unchecked((byte)pcm);data[2*i+1]=unchecked((byte)(pcm>>8));
        }
        return new AudioStreamWav {Data=data,MixRate=sampleRate,Format=AudioStreamWav.FormatEnum.Format16Bits};
    }
}
