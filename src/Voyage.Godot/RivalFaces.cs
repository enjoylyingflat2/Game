using Godot;

namespace Voyage.Presentation;

// Narrative labels, not market, routing or AI rules.
// Use only the observed actor's stable id: a copied report does not imply the rival is ashore.
internal sealed record RivalFace(string Captain,string Salute,string Art)
{
    internal static RivalFace? Of(string id)=>id switch
    {
        "ink"=>new("邵文墨","帳要對得上，天色不等人。","ink-b.webp"),
        "coral"=>new("梁珊","好價不一定等人，好貨倒可以。","coral-b.webp"),
        "brass"=>new("許銅安","上岸再喝茶。海口的風，最不念舊。","brass-b.webp"),
        _=>null
    };

    public Texture2D? LoadArt()
    {
        string path="res://Art/People/Rivals/"+Art;
        return ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
    }
}
