using Voyage.Core;

namespace Voyage.Tests;

public sealed class LinPaperRankTests
{
    static FreeCrewRoute Paper(string name,int age,long take,int days=15)=>
        new(name,name,"deerskin","鹿皮",6,"抄報船","1628/03/30",age,days,0,5,0,take,take);

    [Fact]
    public void AnAlmostEquivalentFresherPriceIsShownBeforeTheHighestArithmeticPrice()
    {
        var input=new[]{
            Paper("highest",44,2622),
            Paper("already-close-in-age",40,2620),
            Paper("fresher-within-ten-percent",25,2376,10),
            Paper("too-low",8,2200),
        };
        Assert.Equal(new[]{"fresher-within-ten-percent","highest"},FreeVoyage.RankLinPapers(input).Select(x=>x.Port));
        Assert.Equal(4,input.Length);
    }

    [Fact]
    public void MateriallyHigherOrOnlyKnownPaperIsNotReplacedWithAWeakerOne()
    {
        var weak=Paper("recent-lower",8,2200);
        var high=Paper("better-lot",44,2622);
        Assert.Empty(FreeVoyage.RankLinPapers([]));
        Assert.Equal(weak,Assert.Single(FreeVoyage.RankLinPapers([weak])));
        Assert.Equal(high,Assert.Single(FreeVoyage.RankLinPapers([weak,high])));
    }
}
