using System.Text.Json.Nodes;
using Voyage.Data;
using Xunit;

namespace Voyage.Tests;

public class DataTests
{
    private static string Source(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory, "data" }.Concat(parts).ToArray()));
    private static Catalog World() => Catalog.Parse(Source("world.json"));

    [Fact]
    public void HasSixHistoricalPortsEightGoodsThreeHullsThreeOriginalCompanies()
    {
        var c = World();
        Assert.Equal(1628, c.StartYear);
        Assert.Equal(6, c.Ports.Length); Assert.Equal(8, c.Goods.Length);
        Assert.Equal(3, c.Hulls.Length); Assert.Equal(3, c.Companies.Length);
        Assert.Contains(c.Ports, p => p.Id == "tayouan");
        // Healthy at target stock even after 10% sell spread, on two separate export routes.
        int M(string p, string g) => c.Ports.Single(x => x.Id == p).Market[g];
        Assert.True(9 * M("tayouan","silk") > 10 * M("yuegang","silk"));
        Assert.True(9 * M("macau","agarwood") > 10 * M("hoian","agarwood"));
    }

    [Theory]
    [InlineData("01-schema","schema")]
    [InlineData("02-duplicate-id","duplicate-id")]
    [InlineData("03-coordinate","coordinate")]
    [InlineData("04-good-range","good-range")]
    [InlineData("05-market-coverage","market-coverage")]
    [InlineData("06-multiplier","multiplier")]
    [InlineData("07-home-reference","home-reference")]
    [InlineData("08-lane-reference","lane-reference")]
    [InlineData("09-timetable","timetable")]
    [InlineData("10-disconnected","disconnected")]
    public void BrokenCatalogIsRejectedForItsOwnFault(string file, string code)
    {
        var ex = Assert.Throws<InvalidDataException>(() => Catalog.Parse(Source("invalid", file + ".json")));
        Assert.StartsWith(code + ":", ex.Message);
    }

    [Fact]
    public void AllOrderedPairsConnectOverSeaInEveryDepartureMonth()
    {
        var c = World();
        int journeys = 0;
        foreach (var from in c.Ports)
        foreach (var to in c.Ports)
        foreach (var m in Enumerable.Range(1,12))
        {
            var legs = c.Route(from.Id, to.Id, m);
            Assert.Equal(c.TravelDays(from.Id, to.Id, m), legs.Sum(l => l.Days));
            if (from.Id == to.Id) { Assert.Empty(legs); continue; }
            Assert.NotEmpty(legs);
            var at = from.Id;
            foreach (var leg in legs)
            {
                Assert.Equal(at, leg.From);
                var def = Assert.Single(c.Lanes.Where(l => (l.From == leg.From && l.To == leg.To)
                    || (l.To == leg.From && l.From == leg.To)));
                Assert.Equal(def.From == leg.From ? def.ForwardDays[m-1] : def.ReturnDays[m-1], leg.Days);
                Assert.True(leg.Days > 0);
                at = leg.To;
            }
            Assert.Equal(to.Id, at);
            journeys++;
        }
        Assert.Equal(360, journeys);
    }

    [Fact]
    public void NeighbouringPortsSeeReversedSeasonalAdvantage()
    {
        var c = World();
        Assert.True(c.TravelDays("tayouan","manila",1) < c.TravelDays("tayouan","manila",7));
        Assert.True(c.TravelDays("manila","tayouan",7) < c.TravelDays("manila","tayouan",1));
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Route("tayouan","manila",0));
        Assert.Throws<ArgumentException>(() => c.Route("tayouan","lost",1));
    }

    [Fact]
    public void BrokenJsonAndAmbiguousFieldsDoNotSlipThrough()
    {
        Assert.Throws<InvalidDataException>(() => Catalog.Parse("{"));
        Assert.StartsWith("duplicate-key:", Assert.Throws<InvalidDataException>(
            () => Catalog.Parse("{\"ports\": [], \"ports\": []}")).Message);
        var doc = JsonNode.Parse(Source("world.json"))!;
        doc["companies"]![0]!["id"] = "player";
        Assert.StartsWith("reserved-id:", Assert.Throws<InvalidDataException>(() => Catalog.Parse(doc.ToJsonString())).Message);
    }
}
