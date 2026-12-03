namespace Voyage.Core;

public sealed record FreeWorkshopStatus(bool Here,bool Unlocked,string Installed,int Capacity,int Rushes,
    long Cost,bool CanInstall);

public sealed partial class FreeVoyage
{
    public const int RefitCostCents=3000, RefitExtraHold=12;
    private string fittedRig="";
    public bool RigJobReady=>riverTrip is {Finished:true}||NorthChartProgress is ("kept" or "returned");
    private int FullSailAllowance=>fittedRig=="light"?2:1;
    public int SailUsesLeft=>Math.Max(0,FullSailAllowance-pressedOnThisVoyage);

    public FreeWorkshopStatus Workshop
    {
        get
        {
            var ship=world.State.Ships[Player];
            bool here=ship.Port=="yuegang";
            bool unlocked=RigJobReady;
            return new(here,unlocked,fittedRig,ship.Capacity,FullSailAllowance,RefitCostCents,
                here&&unlocked&&fittedRig==""&&ship.Cash>=RefitCostCents);
        }
    }

    public bool InstallRig(string option)
    {
        if(!Workshop.CanInstall||option is not ("light" or "wide"))return false;
        var ship=world.State.Ships[Player];
        ship.Cash-=RefitCostCents;
        if(option=="wide")ship.Capacity+=RefitExtraHold;
        fittedRig=option;
        RememberDockStep("rig",option);
        Note("rig",option=="wide"
            ?$"月港帆棚擴了海信號的艙梁，實際貨艙上限增 {RefitExtraHold} 件。"
            :"月港帆棚調了海信號的風索。每趟可借風兩次，照舊看季風和備糧。");
        return true;
    }
}
