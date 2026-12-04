namespace Voyage.Core;

/// <summary>Information this pilot personally retains about prior calls. No market or foreign account references.</summary>
public sealed class PilotMemory
{
    private readonly IReadOnlyDictionary<string, int> _lastCalls;
    public PilotMemory() : this(new Dictionary<string, int>()) {}
    internal PilotMemory(IReadOnlyDictionary<string, int> calls) => _lastCalls = calls;
    public int LastCall(string port) => _lastCalls.GetValueOrDefault(port, -1);
}

public sealed record TradePlan(string Destination, string Good, int Units, string Reason,
    int QuoteDay, string Source, long ExpectedUnitMargin, int SailDays);

/// <summary>Prices enter this interface only through quotations delivered to the ship. The second
/// argument is the nautical chart (port IDs and travel times), never a delegate back into World.</summary>
public static class MerchantPolicy
{
    public static TradePlan? Choose(View ship, IReadOnlyDictionary<string, int> chart,
        PilotMemory memory, int day, int ticket)
    {
        if (ship.Port == "" || chart.Count == 0 || !ship.Known.TryGetValue(ship.Port, out var local))
            return null;
        var routes = chart.Where(x => x.Key != ship.Port && x.Value > 0)
            .OrderBy(x => x.Key, StringComparer.Ordinal).ToArray();
        if (routes.Length == 0) return null;
        var coastal = ship.Id.StartsWith("coast", StringComparison.Ordinal);
        var free = ship.Capacity - ship.Cargo.Values.Sum();
        // Exploration brings port reports back into circulation; distance still costs real supplies.
        var n = (int)((uint)ticket % (uint)routes.Length);
        var scout = routes.OrderBy(x => memory.LastCall(x.Key) < 0 ? 0 : 1)
            .ThenBy(x => memory.LastCall(x.Key) < 0 ? 0 : memory.LastCall(x.Key))
            .ThenBy(x => coastal ? x.Value : 0).ThenBy(x => (Array.IndexOf(routes, x) + n) % routes.Length).First();
        TradePlan? best = null;
        decimal bestScore = decimal.MinValue;
        for (var i = 0; i < routes.Length; i++)
        {
            var route = routes[(n + i) % routes.Length];
            if (!ship.Known.TryGetValue(route.Key, out var remote)) continue;
            var age = Math.Max(0, day - remote.Day);
            foreach (var (good, ask) in local.Ask.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (ask <= 0 || !remote.Bid.TryGetValue(good, out var bid)) continue;
                var costReserve = (long)Math.Max(0, route.Value - ship.Supplies) * World.SupplyCents;
                var units = (int)Math.Min(Math.Min(Math.Max(free, 0), coastal ? 4 : 12),
                    Math.Max(0, ship.Cash - costReserve) / ask);
                if (units < 1) continue;
                var spread = (long)bid - ask;
                var discounted = spread > 0 ? (decimal)spread * 30 / (30 + age) : spread;
                var score = (discounted * units - (long)route.Value * World.SupplyCents) / route.Value;
                if (score <= 0 || score <= bestScore) continue;
                bestScore = score;
                best = new(route.Key, good, units, "船上報價扣除補給、航日和消息折舊後，預估日利最高",
                    remote.Day, remote.Source, spread, route.Value);
            }
        }
        // Search periodically even when a mature route is profitable. Never force a stock shortage.
        if (best is not null && (uint)ticket % (coastal ? 7u : 17u) != 0) return best;
        if (!ship.Known.TryGetValue(scout.Key, out var seen))
        {
            var sample = local.Ask.Where(k => k.Value > 0 && k.Value +
                        (long)Math.Max(0, scout.Value - ship.Supplies) * World.SupplyCents <= ship.Cash)
                .OrderBy(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).FirstOrDefault();
            return new(scout.Key, sample.Key ?? "", sample.Key != null && free > 0 ? 1 : 0,
                "未收到目的港行情；前往偵察，最多攜帶一件低價樣貨", -1, "", 0, scout.Value);
        }
        return new(scout.Key, "", 0, "沒有足夠可信的利差，或定期探訪久未靠泊的港口",
            seen.Day, seen.Source, 0, scout.Value);
    }

    /// <summary>Pure rerouting rule: require fresh delivered news and at least 25% higher
    /// expected receipts per remaining day. Candidate routes must already be feasible.</summary>
    public static string? Divert(View ship, IReadOnlyDictionary<string, int> routes,
        int lastDecisionDay, int today)
    {
        if (ship.Port != "" || ship.Destination == "" || ship.Cargo.Values.Sum() == 0 ||
            lastDecisionDay == today || !ship.Known.TryGetValue(ship.Destination, out var old)) return null;
        decimal Value(Quote q) => ship.Cargo.Sum(p => (decimal)p.Value * q.Bid.GetValueOrDefault(p.Key));
        var baseline = Value(old) / Math.Max(1, ship.Remaining);
        return routes.Where(r => r.Key != ship.Destination && r.Value > 0 && r.Value <= ship.Supplies &&
                ship.Known.TryGetValue(r.Key, out var q) && q.Day > lastDecisionDay && q.Day <= today &&
                Value(q) / r.Value > baseline * 1.25m)
            .OrderByDescending(r => Value(ship.Known[r.Key]) / r.Value).ThenBy(r => r.Key, StringComparer.Ordinal)
            .Select(r => r.Key).FirstOrDefault();
    }
}

public sealed record PilotDecision(int Day, string Actor, string Port, Order Command, Outcome Result,
    string Reason, string IntendedPort, int SourceDay, string SourceShip);

/// <summary>Commands are not privileged. A chronicle can subscribe to every attempted order
/// (including market refusals); this controller never reads stock or another ship's account.</summary>
public sealed class MerchantFleet
{
    private readonly string[] _ports;
    private readonly string[] _ids;
    private readonly int? _expectedSeed;
    public MerchantFleet(IEnumerable<string> ports, IEnumerable<string> actors, int? seed = null)
    {
        _expectedSeed = seed;
        _ports = ports.Order(StringComparer.Ordinal).ToArray();
        _ids = actors.Where(a => a != "player").Order(StringComparer.Ordinal).ToArray();
    }

    // Stateless per-ship random stream: adding a pilot or replaying the orders cannot disturb markets.
    private static int Ticket(string actor, int day, int seed)
    {
        uint x = unchecked(2166136261u ^ (uint)seed);
        foreach (char ch in actor) x = unchecked((x ^ ch) * 16777619u);
        x = unchecked((x ^ (uint)day) * 0x9e3779b9u); x ^= x >> 16;
        x = unchecked(x * 0x85ebca6bu); x ^= x >> 13;
        return (int)(x & 0x7fffffff);
    }

    // Invoke once each in-game day BEFORE the caller advances the world's clock.
    public void Act(World world, Action<PilotDecision>? log = null)
    {
        if (_expectedSeed.HasValue && _expectedSeed.Value != world.PilotSeed) throw new InvalidOperationException("商船種子與存檔不同。");
        for (int i = 0; i < _ids.Length; i++)
        {
            // Rotate the priority: no one owns the first berth every day.
            var id = _ids[(i + world.Day % _ids.Length) % _ids.Length];
            var book = world.PilotNotebook(id);
            var v = world.Observe(id);
            Outcome Send(Order order, string reason, string intended = "", int date = -1, string source = "")
            {
                var result = world.Apply(order);
                log?.Invoke(new(world.Day, id, v.Port, order, result, reason, intended, date, source));
                return result;
            }
            if (v.Port == "")
            {
                // A ship cannot act on a new destination just because another ship learned a price.
                // Check the date of personally delivered reports before computing the diversion chart.
                if (!v.Known.Any(q => q.Key != v.Destination && q.Value.Day > book.LastDecision)) continue;
                var redirects = _ports.Where(p => p != v.Destination)
                    .ToDictionary(p => p, p => world.RedirectDays(id, p), StringComparer.Ordinal);
                var alternative = MerchantPolicy.Divert(v, redirects, book.LastDecision, world.Day);
                if (alternative != null)
                {
                    var q = v.Known[alternative];
                    Send(new(id, "reroute", alternative), "船傳新消息：貨值／剩餘航日至少改善四分之一",
                        alternative, q.Day, q.Source);
                }
                continue;
            }
            // If departure failed yesterday, don't round-trip the same cargo at the same counter.
            if (book.Origin != v.Port)
            {
                foreach (var (good, units) in v.Cargo.Where(x => x.Value > 0).OrderBy(x => x.Key, StringComparer.Ordinal))
                    Send(new(id, "sell", good, units), "異港靠岸，按實收貨款結清本船貨物", v.Port);
                v = world.Observe(id);
            }
            var chart = _ports.Where(p => p != v.Port).ToDictionary(p => p,
                p => world.TravelDays(v.Port, p), StringComparer.Ordinal);
            var plan = MerchantPolicy.Choose(v, chart, book.Calls, world.Day, Ticket(id, world.Day, world.PilotSeed));
            if (plan == null) continue;
            var need = Math.Max(0, plan.SailDays - v.Supplies);
            if (need > 0 && !Send(new(id, "refill", "", need), "先用自己的錢買足航程補給",
                plan.Destination, plan.QuoteDay, plan.Source).Ok) continue;
            var unitsWanted = plan.Units;
            if (plan.Good != "" && unitsWanted > 0)
            {
                // No inventory oracle: reduce a rejected all-or-nothing offer at the counter.
                while (unitsWanted > 0)
                {
                    var receipt = Send(new(id, "buy", plan.Good, unitsWanted), plan.Reason,
                        plan.Destination, plan.QuoteDay, plan.Source);
                    if (receipt.Ok) break;
                    if (receipt.Reason is not ("stock" or "quota" or "cash" or "capacity")) break;
                    unitsWanted /= 2;
                }
            }
            Send(new(id, "sail", plan.Destination), plan.Reason, plan.Destination,
                plan.QuoteDay, plan.Source);
        }
    }
}

public sealed partial class World
{
    // Update only inside the rule engine's ledger hook: replaying the same orders rebuilds
    // exactly the same books. No decisions mutate persistent state out of band.
    internal int PilotSeed => State.Seed;
    private void RecordPilotEntry(string actor, string kind, string port)
    {
        var s = State.Ships[actor];
        switch (kind)
        {
            case "buy": s.PilotOrigin = port; break;
            case "sail": s.PilotCalls[port] = Day; s.PilotLastDecision = Day; break;
            case "reroute": s.PilotLastDecision = Day; break;
            case "arrive": s.PilotCalls[port] = Day; break;
        }
    }
    internal (PilotMemory Calls, string Origin, int LastDecision) PilotNotebook(string actor)
    {
        var s = State.Ships[actor];
        return (new PilotMemory(s.PilotCalls), s.PilotOrigin, s.PilotLastDecision);
    }
}
