namespace Voyage.Core;

public sealed record FreeDepotLot(string Good,string Name,int Aboard,int Stored,int Reserved);
public sealed record FreeDepotStatus(bool Here,int Used,int Maximum,int AboardFree,long Cash,FreeDepotLot[] Lots);

public sealed partial class FreeVoyage
{
    public const int MacauDepotCapacity=8,MacauStoreUnitCents=12;
    private readonly Dictionary<string,int> macauDepot=new(StringComparer.Ordinal);

    private int KeepRiverCargo(string good)=>riverTrip is {Finished:false} trip&&RiverRoutes.Any(r=>r.Id==trip.Route&&r.Good==good)?trip.Loaded:0;

    public FreeDepotStatus MacauDepot
    {
        get
        {
            var ship=world.State.Ships[Player];
            bool here=ship.Port=="macau";
            var lots=here?catalog.Goods.Select(g=>new FreeDepotLot(g.Id,g.Name,ship.Cargo.GetValueOrDefault(g.Id),macauDepot.GetValueOrDefault(g.Id),KeepRiverCargo(g.Id)))
                .Where(x=>x.Aboard>0||x.Stored>0).OrderBy(x=>x.Good,StringComparer.Ordinal).ToArray():[];
            return new(here,macauDepot.Values.Sum(),MacauDepotCapacity,ship.Capacity-ship.Cargo.Values.Sum(),ship.Cash,lots);
        }
    }

    public Outcome StoreAtMacau(string good,int count)
    {
        var ship=world.State.Ships[Player];
        if(ship.Port!="macau")return Outcome.No("depot-location");
        if(count<1||count>MacauDepotCapacity||!catalog.Goods.Any(g=>g.Id==good))return Outcome.No("depot-lot");
        if(ship.Cargo.GetValueOrDefault(good)<count)return Outcome.No("cargo");
        if(ship.Cargo.GetValueOrDefault(good)-count<KeepRiverCargo(good))return Outcome.No("depot-pledged");
        if(macauDepot.Values.Sum()+count>MacauDepotCapacity)return Outcome.No("depot-full");
        long fee=count*MacauStoreUnitCents;
        if(ship.Cash<fee)return Outcome.No("cash");
        ship.Cash-=fee;
        int left=ship.Cargo[good]-count;
        if(left==0)ship.Cargo.Remove(good);else ship.Cargo[good]=left;
        macauDepot[good]=macauDepot.GetValueOrDefault(good)+count;
        RememberDockStep("macau-store",good,count);
        Note("macau-depot",$"澳門寄放{CargoName(good)} {count} 件，付 {Money(fee)} 銀。仍是你的貨；不算賣出。");
        return Outcome.Yes(count,fee);
    }

    public Outcome RetrieveAtMacau(string good,int count)
    {
        var ship=world.State.Ships[Player];
        if(ship.Port!="macau")return Outcome.No("depot-location");
        if(count<1||count>MacauDepotCapacity||!catalog.Goods.Any(g=>g.Id==good))return Outcome.No("depot-lot");
        if(macauDepot.GetValueOrDefault(good)<count)return Outcome.No("depot-short");
        if(ship.Cargo.Values.Sum()+count>ship.Capacity)return Outcome.No("capacity");
        int left=macauDepot[good]-count;
        if(left==0)macauDepot.Remove(good);else macauDepot[good]=left;
        ship.Cargo[good]=ship.Cargo.GetValueOrDefault(good)+count;
        RememberDockStep("macau-retrieve",good,count);
        Note("macau-depot",$"從澳門寄棧取回{CargoName(good)} {count} 件。領回不另外扣銀。");
        return Outcome.Yes(count);
    }
}
