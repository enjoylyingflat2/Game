namespace Voyage.Core;

public sealed record FreeHallPreview(string Port,string PortName,string Good,string GoodName,int Level,
    int WindowQuota,int NextWindowQuota,long NextCostCents,bool CanBuild);

public sealed partial class FreeVoyage
{
    /// <summary>Only read the player's own hall and quota in the port where the ship has stopped.</summary>
    public FreeHallPreview? LocalHall(string good)
    {
        if(AtSea)return null;
        var item=catalog.Goods.FirstOrDefault(g=>g.Id==good);
        if(item is null)return null;
        var player=world.State.Ships[Player];
        int level=player.Halls.GetValueOrDefault(player.Port);
        int next=Math.Min(World.TopHallLevel,level+1);
        long cost=level==World.TopHallLevel?0:World.HallBuildCost(level);
        return new(player.Port,PortName(player.Port),good,CargoName(good),level,
            World.WindowQuota(item.TargetStock,level),World.WindowQuota(item.TargetStock,next),
            cost,level<World.TopHallLevel&&player.Cash>=cost);
    }

    public int OwnHallLevel(string port)=>ports.ContainsKey(port)
        ?world.State.Ships[Player].Halls.GetValueOrDefault(port):0;

    public Outcome UpgradeHall()
    {
        if(AtSea)return Outcome.No("at-sea");
        RememberDockStep("hall");
        var port=Status.Port;
        var result=world.Apply(new(Player,"build",""));
        int level=world.State.Ships[Player].Halls.GetValueOrDefault(port);
        Note(result.Ok?"hall":"blocked",result.Ok
            ?$"{PortName(port)}商館升至 {level} 級，支出 {Money(result.Cents)} 銀。只增加海信號的本港買入額。"
            :$"未能升級商館：{(result.Reason=="level"?"已是三級":Explain(result.Reason))}。");
        return result;
    }
}

public sealed partial class World
{
    internal const int TopHallLevel=3;
    internal static long HallBuildCost(int level)=>(level+1)*1400L;
    internal static int WindowQuota(int target,int level)=>Math.Max(1,target*(12+6*level)/100);
}
