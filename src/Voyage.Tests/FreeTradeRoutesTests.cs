using Voyage.Core;

namespace Voyage.Tests;

public sealed class FreeTradeRoutesTests
{
    [Fact]
    public void KnownOpeningRoutesAreReadOnlyDistinctAndFundable()
    {
        foreach(var origin in FreeVoyage.StartingOrigins)
        {
            var game=new FreeVoyage(WorldResources.DefaultJson(),FreeVoyage.DefaultSeed,origin.Id);
            var before=game.Status;
            var routes=game.TradeRoutes();
            Assert.NotEmpty(routes);
            Assert.InRange(routes.Length,1,2);
            Assert.Equal(routes.Length,routes.Select(r=>r.Port).Distinct().Count());
            foreach(var route in routes)
            {
                Assert.True(route.NetCents>0);
                Assert.InRange(route.Eta,0,110);
                if(route.BuyCents is long cost)
                    Assert.Equal(cost,game.TradePreview(route.Good,route.Units).BuyCents);
                if(route.ReportAge is int reportAge)
                    Assert.InRange(reportAge,0,40);
            }
            Assert.Equal(before,game.Status);
            Assert.Equal(routes,game.TradeRoutes());
            Assert.True(game.SetCourse("tayouan").Ok);
            Assert.Empty(game.TradeRoutes());
        }
    }
}
