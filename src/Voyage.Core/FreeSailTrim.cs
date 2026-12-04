namespace Voyage.Core;

public sealed record FreeSailTrim(bool Available,string Reason,int? AfterRemaining,int? AfterSupplies);

public sealed partial class FreeVoyage
{
    int pressedOnThisVoyage;

    public FreeSailTrim SailTrim
    {
        get
        {
            if(!AtSea)return new(false,"靠岸時不能借風。",null,null);
            if(TideChoice!=null)return new(false,"先決定如何應付霧潮。",null,null);
            if(pressedOnThisVoyage>=FullSailAllowance)return new(false,"這一趟借風次數已用完；靠港後才再試。",null,null);
            var ship=world.State.Ships[Player];
            var leg=ship.Path[0];
            if(ship.Remaining<=2||leg.Days-ship.LegDay<2)
                return new(false,"接近轉向或港口，現在不宜扯滿帆。",null,null);
            if(ship.Supplies<=ship.Remaining)
                return new(false,"只有到港所需的糧，不宜再多耗一日。",null,null);
            int phase=(world.Day%365)*12/365+1;
            var change=(Point(leg.B).Lat-Point(leg.A).Lat)*Math.Sign(leg.End-leg.Start);
            bool favorable=phase switch {
                11 or 12 or 1 or 2 or 3=>change<-.15,
                >=5 and <=9=>change>.15,
                _=>false
            };
            return favorable?new(true,"順季風，可花 3 日糧，在 1 日內行平時 2 日的路。",ship.Remaining-2,ship.Supplies-3)
                :new(false,"目前這一段不是順季風。",null,null);
        }
    }

    public bool PressFullSail()
    {
        if(!SailTrim.Available)return false;
        pressedOnThisVoyage++;
        RememberDockStep("press-sail");
        AdvanceOneDay(false,press:true);
        if(TideChoice==null&&LastEvent==null)
            Note("press-sail","借季風走了兩日航程；日曆過一日、耗三日糧。");
        return true;
    }
}
