using System;
using System.Collections.Generic;
using Godot;

namespace Voyage.Presentation;

/// <summary>Optional original art does not hold or look up any market information.</summary>
internal static class CargoIllustrations
{
    static readonly HashSet<string> Known=new(StringComparer.Ordinal) {
        "silk","porcelain","sugar","deerskin","copper","camphor","agarwood","rice"
    };
    static readonly Dictionary<string,Texture2D?> Textures=new(StringComparer.Ordinal);

    public static Texture2D? Load(string good)
    {
        if(!Known.Contains(good))return null;
        if(Textures.TryGetValue(good,out var texture))return texture;
        var path=$"res://Art/Cargo/{good}-b.png";
        texture=ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
        Textures.Add(good,texture);
        return texture;
    }

    public static void Set(Button button,Texture2D? texture,int iconWidth=28)
    {
        if(texture==null)return;
        if(button.Icon!=texture)button.Icon=texture;
        button.AddThemeConstantOverride("icon_max_width",iconWidth);
        button.AddThemeConstantOverride("h_separation",8);
        button.IconAlignment=HorizontalAlignment.Left;
    }
}
