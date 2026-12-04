using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Voyage.Data;

public sealed record Port(string Id, string Name, double Lat, double Lon, Dictionary<string, int> Market);
public sealed record Good(string Id, string Name, int BaseCents, int TargetStock);
public sealed record Hull(string Id, string Name, int Capacity);
public sealed record Company(string Id, string Name, string Home);
public sealed record SeaPoint(double Lat, double Lon);
public sealed record RouteLeg(string From, string To, int Days);
// Endpoints are the two port IDs. The points trace the offshore part of the corridor.
// The two 12-month timetables are data (days at sea), not a per-frame wind simulation.
public sealed record Lane(string From, string To, SeaPoint[] Via, int[] ForwardDays, int[] ReturnDays);

public sealed class Catalog
{
    public required int SchemaVersion { get; init; }
    public required int StartYear { get; init; }
    public required Port[] Ports { get; init; }
    public required Good[] Goods { get; init; }
    public required Hull[] Hulls { get; init; }
    public required Company[] Companies { get; init; }
    public required Lane[] Lanes { get; init; }

    private readonly Dictionary<(string, string, int), int> days = new();
    private readonly Dictionary<(string, string, int), RouteLeg[]> routes = new();
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    public static Catalog Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            CheckMemberNames(doc.RootElement);
            var cat = doc.RootElement.Deserialize<Catalog>(Options)
                ?? throw Bad("json", "缺少根物件");
            cat.Validate();
            return cat;
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("json: " + e.Message, e);
        }
    }

    private static void CheckMemberNames(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in node.EnumerateObject())
            {
                if (!names.Add(p.Name)) throw Bad("duplicate-key", p.Name);
                CheckMemberNames(p.Value);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
            foreach (var child in node.EnumerateArray()) CheckMemberNames(child);
    }

    private static InvalidDataException Bad(string code, string detail) => new($"{code}: {detail}");

    private void Validate()
    {
        if (SchemaVersion != 1) throw Bad("schema", "只支援版本 1");
        if (StartYear is < 1624 or > 1633) throw Bad("era", "含大員的三年切片需落在 1624～1635");
        if (Ports?.Length is not (>= 6 and <= 8) || Goods?.Length is not (>= 8 and <= 12)
            || Hulls?.Length != 3 || Companies?.Length != 3 || Lanes is not { Length: > 0 and <= 28 })
            throw Bad("counts", "需要 6～8 港、8～12 貨、3 船、3 家商號與航路");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        void Register(string? id, string? name)
        {
            if (id is null || !Regex.IsMatch(id, "^[a-z][a-z0-9_]{0,47}\\z")) throw Bad("id", id ?? "null");
            if (!ids.Add(id)) throw Bad("duplicate-id", id);
            if (string.IsNullOrWhiteSpace(name)) throw Bad("name", id);
        }
        foreach (var g in Goods)
        {
            if (g is null) throw Bad("null-row", "goods");
            Register(g.Id, g.Name);
            if (g.BaseCents is < 10 or > 1_000_000 || g.TargetStock is < 2 or > 10_000)
                throw Bad("good-range", g.Id);
        }
        var productIds = Goods.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var p in Ports)
        {
            if (p is null) throw Bad("null-row", "ports");
            Register(p.Id, p.Name);
            if (!Coordinate(p.Lat, p.Lon)) throw Bad("coordinate", p.Id);
            if (p.Market is null || !productIds.SetEquals(p.Market.Keys))
                throw Bad("market-coverage", p.Id);
            if (p.Market.Values.Any(n => n is < 650 or > 2000)) throw Bad("multiplier", p.Id);
        }
        foreach (var h in Hulls)
        {
            if (h is null) throw Bad("null-row", "hulls");
            Register(h.Id, h.Name);
            if (h.Capacity is < 1 or > 1000) throw Bad("hull-range", h.Id);
        }
        var portIds = Ports.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var c in Companies)
        {
            if (c is null) throw Bad("null-row", "companies");
            Register(c.Id, c.Name);
            if (c.Id == "player" || Regex.IsMatch(c.Id, @"^coast[0-9]+\z")) throw Bad("reserved-id", c.Id);
            if (!portIds.Contains(c.Home)) throw Bad("home-reference", c.Id);
        }
        var pairs = new HashSet<(string, string)>();
        foreach (var l in Lanes)
        {
            if (l is null) throw Bad("null-row", "lanes");
            if (l.From == l.To || !portIds.Contains(l.From) || !portIds.Contains(l.To))
                throw Bad("lane-reference", $"{l.From}/{l.To}");
            var pair = string.CompareOrdinal(l.From, l.To) < 0 ? (l.From, l.To) : (l.To, l.From);
            if (!pairs.Add(pair)) throw Bad("duplicate-lane", $"{l.From}/{l.To}");
            if (l.Via is not { Length: > 0 } || l.Via.Any(v => v is null || !Coordinate(v.Lat, v.Lon)))
                throw Bad("lane-waypoint", $"{l.From}/{l.To}");
            if (!Timetable(l.ForwardDays) || !Timetable(l.ReturnDays))
                throw Bad("timetable", $"{l.From}/{l.To}");
        }
        IndexRoutes();
        // Distinct directed sea lanes with a margin even after the 10% spread.
        if (Lanes.Count(l => Goods.Any(g => Ports.First(p => p.Id == l.From).Market[g.Id] * 10
              < Ports.First(p => p.Id == l.To).Market[g.Id] * 9 ||
              Ports.First(p => p.Id == l.To).Market[g.Id] * 10
              < Ports.First(p => p.Id == l.From).Market[g.Id] * 9)) < 2)
            throw Bad("trade-routes", "至少兩條有基準價差的航道");
    }

    private static bool Coordinate(double lat, double lon) => double.IsFinite(lat) && double.IsFinite(lon)
        && lat is >= -90 and <= 90 && lon is >= -180 and <= 180;
    private static bool Timetable(int[]? values) => values is { Length: 12 } && values.All(d => d is > 0 and <= 365);

    // Floyd-Warshall on this compact maritime network; never interpolate a straight line inland.
    private void IndexRoutes()
    {
        const int inf = 100_000;
        var index = Ports.Select((p, i) => (p.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        var n = Ports.Length;
        for (var month = 1; month <= 12; month++)
        {
            var D = new int[n, n];
            var next = new int[n, n];
            var direct = new int[n, n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) { D[i, j] = i == j ? 0 : inf; next[i,j] = -1; }
            foreach (var l in Lanes)
            {
                var a = index[l.From]; var b = index[l.To];
                D[a,b] = direct[a,b] = l.ForwardDays[month - 1];
                D[b,a] = direct[b,a] = l.ReturnDays[month - 1];
                next[a,b] = b; next[b,a] = a;
            }
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        if (D[i,k] + D[k,j] < D[i,j])
                        { D[i,j] = D[i,k] + D[k,j]; next[i,j] = next[i,k]; }
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            {
                if (D[i,j] == inf) throw Bad("disconnected", $"{Ports[i].Id}/{Ports[j].Id}");
                var key = (Ports[i].Id, Ports[j].Id, month);
                days.Add(key, D[i,j]);
                var legs = new List<RouteLeg>();
                for (int a = i, b; a != j; a = b)
                {
                    b = next[a,j];
                    legs.Add(new RouteLeg(Ports[a].Id, Ports[b].Id, direct[a,b]));
                }
                routes.Add(key, legs.ToArray());
            }
        }
    }

    public RouteLeg[] Route(string from, string to, int month)
    {
        _ = TravelDays(from, to, month);
        return (RouteLeg[])routes[(from, to, month)].Clone();
    }

    public int TravelDays(string from, string to, int month)
    {
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month));
        return days.TryGetValue((from, to, month), out var d) ? d :
            throw new ArgumentException($"未知航點：{from}/{to}");
    }
}
