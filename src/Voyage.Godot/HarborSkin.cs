using System.Collections.Generic;
using Godot;

namespace Voyage.Presentation;

/// <summary>Original-image anchoring coordinates. Reading a skin doesn't expose game data.</summary>
internal sealed record HarborSkin(string Prefix,string Place,string Caption,string Exterior,string Market,
    string Tavern,string Supplies,string Topic,Vector2 MarketPin,Vector2 TavernPin,Vector2 SupplyPin,
    string? Room=null,string? SpareRoom=null,string? Keeper=null,string? MarketRoom=null)
{
    internal Vector2 Pin(int index)=>index switch {0=>MarketPin,1=>TavernPin,_=>SupplyPin};
    internal string Station(int index)=>index switch {0=>Market,1=>Tavern,_=>Supplies};

    internal static readonly IReadOnlyDictionary<string,HarborSkin> ByPort=new Dictionary<string,HarborSkin>
    {
        ["yuegang"]=new("Yuegang","月港","漲潮埠","res://Art/Yuegang/harbor-b.webp","交易所","望潮酒館","補給碼頭","silk",
            new(.12f,.70f),new(.36f,.56f),new(.85f,.79f),
            "res://Art/Yuegang/tavern-host.webp","res://Art/Yuegang/tavern.webp","res://Art/Yuegang/tavern-keeper.png","res://Art/Yuegang/market-interior-b.webp"),
        ["tayouan"]=new("Tayouan","大員","港邊","res://Art/Ports/tayouan/harbor.webp","交易所","港邊酒館","補給碼頭","deerskin",
            new(.15f,.62f),new(.535f,.55f),new(.74f,.65f),"res://Art/Ports/tayouan/tavern-host.webp"),
        ["macau"]=new("Macau","澳門","石階灣","res://Art/Ports/macau/harbor.webp","青花布埠","拱門酒館","石埠補給","porcelain",new(.20f,.66f),new(.49f,.62f),new(.70f,.73f)),
        ["manila"]=new("Manila","馬尼拉","河口港","res://Art/Ports/manila/harbor.webp","芒棚秤市","藍門酒館","吊架碼頭","sugar",new(.19f,.64f),new(.42f,.56f),new(.74f,.63f)),
        ["hoian"]=new("HoiAn","會安","河岸埠","res://Art/Ports/hoian/harbor.webp","沉香糖市","河埠茶肆","竹纜補給","agarwood",new(.224f,.57f),new(.462f,.46f),new(.700f,.51f),"res://Art/Ports/hoian/tea-room-b.webp"),
        ["nagasaki"]=new("Nagasaki","長崎","山灣埠","res://Art/Ports/nagasaki/harbor.webp","銅米行","山灣茶屋","石階補給","copper",new(.214f,.57f),new(.424f,.49f),new(.709f,.55f),"res://Art/Ports/nagasaki/tavern-host.webp")
    };
}
