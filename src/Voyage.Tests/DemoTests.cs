using Voyage.Core;

namespace Voyage.Tests;

public class DemoTests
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
