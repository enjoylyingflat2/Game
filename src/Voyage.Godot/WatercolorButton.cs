using Godot;

namespace Voyage.Presentation;

/// <summary>The same original brush impression on sea and shore. Insets protect the feathery ends.</summary>
internal static class WatercolorButton
{
    const string Brush="res://Art/Ui/brush-ticket-b.png";
    static Texture2D? texture;
    internal static void Apply(Button b,bool ink=false,int h=9,int v=5)
    {
        texture??=ResourceLoader.Load<Texture2D>(Brush);
        if(texture==null)return;
        void Skin(string state,string tint)
        {
            var s=new StyleBoxTexture{Texture=texture,ModulateColor=new Color(tint),
                TextureMarginLeft=11,TextureMarginRight=11,TextureMarginTop=4,TextureMarginBottom=4,
                ContentMarginLeft=h,ContentMarginRight=h,ContentMarginTop=v,ContentMarginBottom=v};
            b.AddThemeStyleboxOverride(state,s);
        }
        void Type(string state,string color)=>b.AddThemeColorOverride(state,new Color(color));
        Skin("normal",ink?"#365b4d":"#faeed5");
        Skin("hover",ink?"#536f57":"#ffffff");
        Skin("pressed","#395748");Skin("hover_pressed","#52664e");Skin("disabled","#c5bfae");
        Type("font_color",ink?"#fff4d9":"#233b32");Type("font_hover_color",ink?"#ffffff":"#52391e");
        Type("font_focus_color",ink?"#fff4d9":"#233b32");Type("font_pressed_color","#fff5dd");
        Type("font_hover_pressed_color","#fff5dd");Type("font_disabled_color","#46554b");
        // Separate from the texture so focus remains visible without a mouse.
        b.AddThemeStyleboxOverride("focus",new StyleBoxFlat{DrawCenter=false,
            BorderWidthBottom=2,BorderWidthTop=1,BorderColor=new Color(ink?"#f4dfa4":"#944b29")});
    }
}
