using Voyage.Core;
using Voyage.Data;

namespace Voyage.Sim;

public sealed record Rivalry(string Type, PilotDecision FirstBuyer, PilotDecision LaterBuyer);
public sealed record Account(string Actor, long CashCents, long CargoAtBaseCents, long SupplyBookCents,
    long OperatingAssetsCents, bool Insolvent);
public sealed record RunResult(int Seed, int Days, int Fleets, int Failed, long Assets,
    decimal LargestAssetShare, decimal LargestFirmShare, decimal? TopRouteGrossShare, int Unvisited,
    string[] UnvisitedPorts, long Decisions, long RejectedOrders, int Arrivals, int AtSeaMeetings,
    Dictionary<string, long> RouteGrossCents, Account[] Accounts, Rivalry? Outbid, Rivalry? Stockout);

/// <summary>Observer of actual receipts, separate from the policy. No access to the simulated stock.</summary>
internal sealed class RunAudit
{
    private sealed class Lot(string origin, int units, long cents)
    {
        public readonly string Origin = origin;
        public int Units = units;
        public long Cents = cents;
    }
    private readonly Dictionary<(string Actor, string Good), Queue<Lot>> lots = new();
    private readonly Dictionary<string, long> gross = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Port, string Good), PilotDecision> lastBuy = new();
    private int tradeDay = -1;
    private long decisions, rejected;
    private Rivalry? outbid, stockout;
    public void Record(PilotDecision d)
    {
        decisions++;
        if (!d.Result.Ok) rejected++;
        if (d.Day != tradeDay) { tradeDay = d.Day; lastBuy.Clear(); }
        var o = d.Command;
        var receipt = d.Result;
        if (o.Kind is not ("buy" or "sell")) return;
        var key = (d.Port, o.Target);
        if (!receipt.Ok)
        {
            // Stock is checked first by the engine. If a previous rival took at least as many units
            // as this order needs, the earlier sale is sufficient to explain the stock refusal.
            // This is NOT proof that a hypothetical order would pass quota, cash and capacity.
            if (o.Kind == "buy" && receipt.Reason == "stock" && lastBuy.TryGetValue(key, out var rival) &&
                rival.Actor != d.Actor && rival.Result.Units >= o.Quantity)
                stockout ??= new("先買者取走的件數足以解釋後買者的缺貨拒單", rival, d);
            return;
        }
        if (o.Kind == "buy")
        {
            if (lastBuy.TryGetValue(key, out var previous) && previous.Actor != d.Actor &&
                receipt.Cents * previous.Result.Units > previous.Result.Cents * receipt.Units)
                outbid ??= new("同日同櫃且沒有中間賣單，對手先買走低價貨；後買者實付均價提高", previous, d);
            lastBuy[key] = d;
            if (!lots.TryGetValue((d.Actor, o.Target), out var q)) lots[(d.Actor, o.Target)] = q = new();
            q.Enqueue(new(d.Port, receipt.Units, receipt.Cents));
        }
        else
        {
            lastBuy.Remove(key);
            // Pro-rate a partially liquidated FIFO lot, leaving all rounding remainder in the tail.
            int sold = receipt.Units;
            long proceeds = receipt.Cents;
            var q = lots[(d.Actor, o.Target)];
            while (sold > 0)
            {
                var head = q.Peek(); int n = Math.Min(sold, head.Units);
                long cost = head.Cents * n / head.Units, sale = proceeds * n / sold;
                var route = string.CompareOrdinal(head.Origin, d.Port) < 0
                    ? head.Origin + "/" + d.Port : d.Port + "/" + head.Origin;
                gross[route] = gross.GetValueOrDefault(route) + sale - cost;
                head.Units -= n; head.Cents -= cost; sold -= n; proceeds -= sale;
                if (head.Units == 0) q.Dequeue();
            }
        }
    }
    public RunResult Finish(World world, Catalog catalog, int seed)
    {
        var prices = catalog.Goods.ToDictionary(g => g.Id, g => g.BaseCents);
        var companyIds = catalog.Companies.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var accounts = world.Actors.Where(id => id != "player").Select(id =>
        {
            var s = world.Observe(id);
            long cargo = s.Cargo.Sum(kv => kv.Value * (long)prices[kv.Key]);
            long reserve = s.Supplies * (long)World.SupplyCents;
            // Failed business = no tradable cargo, cannot buy a single item locally and
            // cannot reach any other port even with every affordable supply day.
            bool insolvent = s.Port != "" && cargo == 0 && s.Known.TryGetValue(s.Port, out var quote) &&
                s.Cash < quote.Ask.Values.Min() &&
                catalog.Ports.Where(p => p.Id != s.Port).All(p =>
                    world.TravelDays(s.Port, p.Id) > s.Supplies + s.Cash / World.SupplyCents);
            return new Account(id, s.Cash, cargo, reserve, s.Cash + cargo + reserve, insolvent);
        }).ToArray();
        long total = accounts.Sum(a => a.OperatingAssetsCents);
        var firms = accounts.Where(a => companyIds.Contains(a.Actor)).ToArray();
        long firmAssets = firms.Sum(a => a.OperatingAssetsCents);
        var arrivals = world.Ledger.Where(e => e.Kind == "arrive" && e.Actor != "player").ToArray();
        var visited = arrivals.Select(e => e.Port).ToHashSet(StringComparer.Ordinal);
        var missed = catalog.Ports.Select(p => p.Id).Where(p => !visited.Contains(p)).Order(StringComparer.Ordinal).ToArray();
        var positive = gross.Values.Where(x => x > 0).ToArray();
        return new(seed, world.Day, accounts.Length, accounts.Count(a => a.Insolvent), total,
            total == 0 ? 0 : (decimal)accounts.Max(a => a.OperatingAssetsCents) / total,
            firmAssets == 0 ? 0 : (decimal)firms.Max(a => a.OperatingAssetsCents) / firmAssets,
            positive.Length == 0 ? null : (decimal)positive.Max() / positive.Sum(), missed.Length,
            missed, decisions, rejected, arrivals.Length, world.Meetings.Count, gross, accounts, outbid, stockout);
    }
}
