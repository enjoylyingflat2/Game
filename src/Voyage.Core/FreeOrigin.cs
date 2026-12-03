namespace Voyage.Core;

public sealed record FreeOrigin(string Id,string Name,long Cash,int Supplies,int Capacity);

public sealed partial class FreeVoyage
{
    public static IReadOnlyList<FreeOrigin> StartingOrigins {get;}=Array.AsReadOnly<FreeOrigin>([
        new("office","信局舊帳",20000,60,36),
        new("sail-loft","帆房學徒",19940,70,36),
        new("warehouse","貨棧親族",19600,60,40)
    ]);

    public FreeOrigin Origin {get;}

    private static FreeOrigin FindOrigin(string? id)=>id==null?StartingOrigins[0]:
        StartingOrigins.FirstOrDefault(x=>x.Id==id)??throw new ArgumentException("沒有這種出身",nameof(id));

    private static bool ValidOrigin(string? origin)=>origin==null||StartingOrigins.Any(x=>x.Id==origin);

    private void ApplyStartingOrigin()
    {
        if(Origin==StartingOrigins[0])return; // Old and default voyages replay exactly as before.
        var own=world.State.Ships[Player];
        own.Cash=Origin.Cash;
        own.Supplies=Origin.Supplies;
        own.Capacity=Origin.Capacity;
    }
}
