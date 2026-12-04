using Voyage.Core;
using Xunit.Abstractions;

namespace Voyage.Tests;

public class DemoTests(ITestOutputHelper output)
{
    static FirstVoyage New()=>new(WorldResources.DefaultJson());

    [Theory]
    [InlineData(0,0,"tayouan",3)]
    [InlineData(1,1,"manila",1)]
    [InlineData(0,1,"tayouan",1)]
    [InlineData(1,0,"manila",3)]
    public void BothCargoSizesAndBothRouteChoicesUseActualAccounts(int route,int hold,string port,int units)
    {
        var voyage=New();
        var opening=voyage.Dashboard;
        Assert.Equal("quotes",voyage.StageId);
        Assert.Empty(voyage.RouteReports());
        Assert.Null(voyage.Settlement);

        voyage.Choose(0); // Read the reports.
        voyage.Choose(hold);
        Assert.Equal(units,voyage.Dashboard.CargoUnits);
        Assert.Equal(opening.CashCents-voyage.PurchaseCents,voyage.Dashboard.CashCents);
        Assert.Empty(voyage.RouteReports()); // No fresh remote report before contact.
        voyage.Choose(0);
        Assert.Equal("encounter",voyage.StageId);
        voyage.Choose(0);
        Assert.Equal("reroute",voyage.StageId);

        var reports=voyage.RouteReports();
        Assert.Equal(2,reports.Length);
        Assert.Equal("tayouan",reports[0].PortId);
        Assert.Equal("manila",reports[1].PortId);
        Assert.True(reports[0].DaysLeft<reports[1].DaysLeft);
        Assert.True(reports[1].QuoteDay>voyage.DepartureEstimate!.QuoteDay);
        Assert.Equal("coast4",reports[1].Source);
        Assert.All(reports,q=>{
            Assert.InRange(q.QuoteDay,0,voyage.Dashboard.Day);
            Assert.NotEmpty(q.Source);
            Assert.Equal((long)q.DaysLeft*World.SupplyCents,q.SuppliesLeftCents);
        });
        int remainingBefore=voyage.Dashboard.Supplies;

        voyage.Choose(route);
        Assert.Equal(port,voyage.ArrivalPortId);
        Assert.Equal(units,voyage.Dashboard.CargoUnits);
        Assert.Equal(reports[route].DaysLeft,remainingBefore-voyage.Dashboard.Supplies);

        voyage.Choose(0);
        Assert.True(voyage.Finished);
        Assert.Equal(0,voyage.Dashboard.CargoUnits);
        CheckLedger(voyage,port,units,opening,reports[route]);

        var reset=New();
        Assert.Equal(opening,reset.Dashboard);
        Assert.Equal("quotes",reset.StageId);
        Assert.Empty(reset.RouteReports());Assert.Null(reset.Settlement);
    }

    [Theory]
    [InlineData("orders",1625,0,"tayouan")]
    [InlineData("orders",1625,1,"tayouan")]
    [InlineData("ordinary",1626,0,"manila")]
    [InlineData("ordinary",1626,1,"manila")]
    public void DatedCourierNewsAndActualNetMakeOppositeRoutesWin(string scenario,int seed,int hold,string expected)
    {
        var round=new FirstVoyageRound(FirstVoyageRound.ParseScenario(scenario),seed);
        (FirstVoyage Voyage,RouteReport[] Quotes) ToDecision()
        {
            var voyage=new FirstVoyage(WorldResources.DefaultJson(),round);
            voyage.Choose(0);voyage.Choose(hold);voyage.Choose(0);voyage.Choose(0);
            Assert.Equal("reroute",voyage.StageId);
            return (voyage,voyage.RouteReports());
        }
        var (near,quotes)=ToDecision();
        var (far,sameQuotes)=ToDecision();
        var before=near.Dashboard;
        Assert.Equal(before,far.Dashboard);Assert.Equal(quotes,sameQuotes);
        Assert.Equal(near.RulesForTest.Hash(),far.RulesForTest.Hash());
        var known=near.RulesForTest.Observe("player").Known;
        foreach(var q in quotes)
        {
            var dispatch=known[q.PortId];
            Assert.Equal((dispatch.Day,dispatch.Source,dispatch.Bid["silk"]),(q.QuoteDay,q.Source,q.BidCents));
            Assert.NotNull(q.DepartureBidCents);
        }
        Assert.Equal("tayouan",quotes[0].PortId);
        Assert.Equal("manila",quotes[1].PortId);
        Assert.True(quotes[0].QuoteDay>quotes[1].QuoteDay);
        Assert.True(quotes[1].QuoteDay>near.DepartureEstimate!.QuoteDay);
        // Scheduled couriers really meet the player. An autonomous ship is allowed to
        // supersede an earlier letter, but its credited source must also have crossed the player.
        foreach(var courier in new[]{"coast2","coast4"}.Concat(quotes.Select(q=>q.Source)).Distinct())
            Assert.Contains(near.RulesForTest.Meetings,m=>
                (m.First=="player"&&m.Second==courier)||(m.Second=="player"&&m.First==courier));

        var charters=near.RulesForTest.Ledger.Where(e=>e.Actor.StartsWith("demo_buyer_",StringComparison.Ordinal)).ToArray();
        if(scenario=="orders")
        {
            Assert.True(charters.Sum(e=>e.Units)>=20);
            Assert.All(charters,e=>{
                Assert.Equal(("buy","tayouan","silk"),(e.Kind,e.Port,e.Target));
                Assert.True(e.Cents>0);
                Assert.InRange(e.Units,1,6);
            });
            Assert.True(quotes[0].BidCents>quotes[0].DepartureBidCents!.Value);
        }
        else Assert.Empty(charters);

        near.Choose(0);near.Choose(0);
        far.Choose(1);far.Choose(0);
        var n=Assert.IsType<VoyageSettlement>(near.Settlement);
        var f=Assert.IsType<VoyageSettlement>(far.Settlement);
        output.WriteLine($"DEMO_ROUTE_EVIDENCE {scenario}/{seed} {n.NetCents} {f.NetCents} crates={n.Units} " +
            $"quote_near={quotes[0].BidCents}@{quotes[0].QuoteDay}:{quotes[0].Source} " +
            $"quote_far={quotes[1].BidCents}@{quotes[1].QuoteDay}:{quotes[1].Source}");
        Assert.Equal(n.PurchaseCents,f.PurchaseCents);
        Assert.Equal(n.Units,f.Units);
        foreach(var voyage in new[]{near,far})
        {
            var ledger=voyage.Settlement!;
            var sale=Assert.Single(voyage.RulesForTest.Ledger.Where(e=>e.Actor=="player"&&e.Kind=="sell"));
            Assert.Equal((sale.Port,sale.Units,sale.Cents),(ledger.PortId,ledger.Units,ledger.SalesCents));
            Assert.Equal(ledger.SalesCents-ledger.PurchaseCents-ledger.SupplyCents,ledger.NetCents);
        }
        Assert.NotEqual(n.NetCents,f.NetCents);
        Assert.NotEqual(quotes[0].IndicativeNetCents,quotes[1].IndicativeNetCents);
        Assert.Equal(expected,quotes[0].IndicativeNetCents>quotes[1].IndicativeNetCents?"tayouan":"manila");
        Assert.Equal(expected,n.NetCents>f.NetCents?"tayouan":"manila");
    }

    [Fact]
    public void ReplayAlternatesAndCliCanReproduceTheSecondRound()
    {
        var first=FirstVoyageRound.ParseArguments([]);
        var second=first.Next();
        Assert.Equal("orders",first.Key);
        Assert.Equal("ordinary",second.Key);
        var third=second.Next();
        Assert.Equal(("orders",1627),(third.Key,third.Seed));
        Assert.Equal(("ordinary",1628),(third.Next().Key,third.Next().Seed));
        Assert.Equal(int.MinValue,(first with{Seed=int.MaxValue}).Next().Seed);
        Assert.Equal(second,FirstVoyageRound.ParseArguments(["--demo-scenario=ordinary"]));
        Assert.Equal(second,FirstVoyageRound.ParseArguments(["--demo-seed=1626","--demo-scenario=ordinary","--screenshot=x"]));
        Assert.Equal(12,FirstVoyageRound.ParseArguments(["--demo-scenario=orders","--demo-seed=12"]).Seed);
        Assert.Throws<ArgumentException>(()=>FirstVoyageRound.ParseArguments(["--demo-scenario=misspelled"]));
        Assert.Throws<ArgumentException>(()=>FirstVoyageRound.ParseArguments(["--demo-seed=12","--demo-seed=14"]));
        var json=WorldResources.DefaultJson();
        var a=new FirstVoyage(json,first);
        var b=new FirstVoyage(json,second);
        Assert.Equal(a.Dashboard,b.Dashboard);
        Assert.NotEqual(a.RulesForTest.Hash(),b.RulesForTest.Hash());
        Assert.Equal(a.RulesForTest.Hash(),new FirstVoyage(json,first).RulesForTest.Hash());
        var c=new FirstVoyage(json,third);
        Assert.Equal(a.Dashboard,c.Dashboard);
        var aMarkets=a.RulesForTest.State.Markets;
        var cMarkets=c.RulesForTest.State.Markets;
        Assert.Contains(aMarkets.Keys,port=>aMarkets[port].Stock.Any(g=>cMarkets[port].Stock[g.Key]!=g.Value));
    }

    private static void CheckLedger(FirstVoyage voyage,string port,int units,VoyageDashboard opening,RouteReport choice)
    {
        var ledger=Assert.IsType<VoyageSettlement>(voyage.Settlement);
        Assert.Equal((port,units),(ledger.PortId,ledger.Units));
        Assert.Equal(choice.IndicativeNetCents,ledger.ChosenForecastCents);
        Assert.Equal(voyage.DepartureEstimate!.NetCents,ledger.OriginalForecastCents);
        Assert.Equal(ledger.SalesCents-ledger.PurchaseCents-ledger.SupplyCents,ledger.NetCents);
        Assert.Equal((long)ledger.Days*World.SupplyCents,ledger.SupplyCents);
        Assert.Equal(opening.CashCents-ledger.PurchaseCents+ledger.SalesCents,voyage.Dashboard.CashCents);
    }
}
