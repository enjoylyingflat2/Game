using System.Buffers;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Voyage.Data;

namespace Voyage.Core;

public enum SaveArea { Play, Test }
public sealed record ReplayFrame(int Day, Order Command, string Hash);
public sealed record ReplayTape(int Seed, string CatalogHash, string? StartingSave, IReadOnlyList<ReplayFrame> Frames);
public sealed record ReplayDrift(int Step, int Day, string Reason, string Expected, string Actual);

public sealed partial class World
{
    private const int SaveVersion = 1;
    private sealed record SaveFile(int Version, string CatalogHash, JsonElement State, string Checksum);
    private static readonly JsonSerializerOptions Disk = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private string? replayStart;

    // Canonical object/ID order; array order is meaningful (commands, ledger and encounters).
    private static string Digest(JsonElement value)
    {
        var data = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(data)) WriteCanonical(writer, value);
        return Convert.ToHexString(SHA256.HashData(data.WrittenSpan));
    }
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var p in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(p.Name);
                    WriteCanonical(writer, p.Value);
                }
                writer.WriteEndObject(); break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray()) WriteCanonical(writer, item);
                writer.WriteEndArray(); break;
            default: value.WriteTo(writer); break;
        }
    }
    private static string CatalogId(Catalog cat) => Digest(JsonSerializer.SerializeToElement(cat, Disk));
    public string Hash() => Digest(JsonSerializer.SerializeToElement(State, Disk));

    public ReplayTape CaptureReplay() => recording
        ? new(State.Seed, CatalogId(catalog), replayStart, frames.ToArray())
        : throw new InvalidOperationException("建立世界時請啟用 recordReplay。");

    public static ReplayDrift? CompareReplays(ReplayTape expected, ReplayTape actual)
    {
        if (expected.Seed != actual.Seed) return new(0, 0, "seed", expected.Seed.ToString(), actual.Seed.ToString());
        if (expected.CatalogHash != actual.CatalogHash)
            return new(0, 0, "catalog", expected.CatalogHash, actual.CatalogHash);
        if (expected.StartingSave != actual.StartingSave)
            return new(0, 0, "starting-save", "原始起點", "起點不同");
        int common = Math.Min(expected.Frames.Count, actual.Frames.Count);
        for (int i = 0; i < common; i++)
        {
            var e = expected.Frames[i]; var a = actual.Frames[i];
            if (e.Day != a.Day) return new(i, e.Day, "day", e.Day.ToString(), a.Day.ToString());
            if (e.Command != a.Command) return new(i, e.Day, "command", e.Command.ToString(), a.Command.ToString());
            if (e.Hash != a.Hash) return new(i, e.Day, "state", e.Hash, a.Hash);
        }
        if (expected.Frames.Count != actual.Frames.Count)
            return new(common, (expected.Frames.Count > common ? expected : actual).Frames[common].Day,
                "length", expected.Frames.Count.ToString(), actual.Frames.Count.ToString());
        return null;
    }

    public static ReplayDrift? VerifyReplay(Catalog catalog, ReplayTape tape)
    {
        if (CatalogId(catalog) != tape.CatalogHash)
            return new(0, 0, "catalog", tape.CatalogHash, CatalogId(catalog));
        World world = tape.StartingSave is null ? new World(catalog, tape.Seed)
            : Decode(catalog, System.Text.Encoding.UTF8.GetBytes(tape.StartingSave), false);
        if (world.State.Seed != tape.Seed)
            return new(0, world.Day, "seed", tape.Seed.ToString(), world.State.Seed.ToString());
        for (int i = 0; i < tape.Frames.Count; i++)
        {
            var f = tape.Frames[i];
            if (world.Day != f.Day) return new(i, f.Day, "day", f.Day.ToString(), world.Day.ToString());
            world.Apply(f.Command);
            string hash = world.Hash();
            if (hash != f.Hash) return new(i, f.Day, "state", f.Hash, hash);
        }
        return null;
    }

    public void Save(string root, string slot, SaveArea area = SaveArea.Play) => SaveAtomic(root, slot, area, null);
    public static World Load(Catalog catalog, string root, string slot, SaveArea area = SaveArea.Play, bool recordReplay = false)
        => Decode(catalog, File.ReadAllBytes(SlotPath(root, slot, area)), recordReplay);

    private static string SlotPath(string root, string slot, SaveArea area)
    {
        if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("缺少存檔根目錄", nameof(root));
        if (string.IsNullOrEmpty(slot) || slot.Length > 40 || !slot.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ArgumentException("槽名只接受 1～40 個英數、底線或連字號", nameof(slot));
        string scope = area switch { SaveArea.Play => "play", SaveArea.Test => "test", _ => throw new ArgumentOutOfRangeException(nameof(area)) };
        // The fixed prefix also avoids Windows device names such as CON.
        return Path.Combine(Path.GetFullPath(root), scope, "slot-" + slot + ".json");
    }

    internal void SaveAtomic(string root, string slot, SaveArea area, Action<string>? afterFlush)
    {
        var path = SlotPath(root, slot, area);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var state = JsonSerializer.SerializeToElement(State, Disk);
            var save = new SaveFile(SaveVersion, CatalogId(catalog), state, Digest(state));
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, save, Disk);
                output.Flush(flushToDisk: true);
            }
            afterFlush?.Invoke(temp);
            // Re-open the bytes that actually reached disk. Only a completely verified temp can replace the old slot.
            _ = Decode(catalog, File.ReadAllBytes(temp), false);
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static World Decode(Catalog catalog, byte[] bytes, bool recordReplay)
    {
        try
        {
            var save = JsonSerializer.Deserialize<SaveFile>(bytes, Disk) ?? throw Invalid("empty");
            if (save.Version != SaveVersion) throw Invalid("version");
            if (save.CatalogHash != CatalogId(catalog)) throw Invalid("catalog");
            if (save.Checksum != Digest(save.State)) throw Invalid("checksum");
            var state = save.State.Deserialize<WorldState>(Disk) ?? throw Invalid("state");
            var world = new World(catalog, state.Seed, recordReplay);
            world.ValidateState(state);
            // JSON object member order is not part of the checksum. Restore the simulation's
            // stable settlement order even if a formatter reordered ship/market keys on disk.
            state.Ships = world.Actors.ToDictionary(id => id, id => state.Ships[id]);
            state.Markets = catalog.Ports.ToDictionary(port => port.Id, port => state.Markets[port.Id]);
            world.State = state;
            if (recordReplay) world.replayStart = System.Text.Encoding.UTF8.GetString(bytes);
            return world;
        }
        catch (JsonException e) { throw new InvalidDataException("存檔 JSON 格式錯誤", e); }
    }
    private static InvalidDataException Invalid(string reason) => new("存檔無效：" + reason);
    private void ValidateState(WorldState state)
    {
        // IDs, not display labels or positions in arrays, bind accounts and cargo to the catalog.
        var portIds = ports.Keys.ToHashSet(StringComparer.Ordinal);
        var goodIds = goods.Keys.ToHashSet(StringComparer.Ordinal);
        if (state.BuyerOffers is not null) throw Invalid("free-sailing-charter");
        if (state.Day < 0 || !portIds.SetEquals(state.Markets.Keys) || !Actors.ToHashSet().SetEquals(state.Ships.Keys) ||
            state.Streams.Values.Any(v => v == 0)) throw Invalid("world");
        void CheckQuotes(Dictionary<string, Quote> quotes)
        {
            foreach (string key in quotes.Keys.ToArray())
            {
                var q = quotes[key];
                if (q is null || q.Port != key || !portIds.Contains(key) || q.Day < 0 || q.Day > state.Day ||
                    string.IsNullOrWhiteSpace(q.Source) || !goodIds.SetEquals(q.Ask.Keys) || !goodIds.SetEquals(q.Bid.Keys) ||
                    q.Ask.Values.Any(v => v < 1) || q.Bid.Values.Any(v => v < 0)) throw Invalid("quote");
                // Restore snapshot immutability; STJ materializes IReadOnlyDictionary as mutable Dictionary.
                quotes[key] = q with
                {
                    Ask = new ReadOnlyDictionary<string,int>(q.Ask.ToDictionary(pair => pair.Key, pair => pair.Value)),
                    Bid = new ReadOnlyDictionary<string,int>(q.Bid.ToDictionary(pair => pair.Key, pair => pair.Value))
                };
            }
        }
        foreach (var market in state.Markets.Values)
        {
            if (market is null || market.Version < 0 || !goodIds.SetEquals(market.Stock.Keys) ||
                !goodIds.SetEquals(market.Recovery.Keys) || market.Stock.Values.Any(x => x < 0)) throw Invalid("market");
            CheckQuotes(market.Known);
        }
        var lanes = catalog.Lanes.Select(l => string.CompareOrdinal(l.From,l.To) < 0 ? (l.From,l.To) : (l.To,l.From)).ToHashSet();
        foreach (var ship in state.Ships.Values)
        {
            if (ship is null || ship.Supplies is < 0 or > 120 || ship.Capacity < 1 ||
                ship.Cargo.Any(x => !goodIds.Contains(x.Key) || x.Value < 0) ||
                ship.Cargo.Values.Sum(x => (long)x) > ship.Capacity || ship.Halls.Any(x => !portIds.Contains(x.Key) || x.Value is < 0 or > 3) ||
                ship.Remaining < 0 || ship.Duration < ship.Remaining ||
                (ship.Port == "" ? (!portIds.Contains(ship.Origin) || !portIds.Contains(ship.Destination) || ship.Remaining == 0)
                                 : (!portIds.Contains(ship.Port) || ship.Remaining != 0))) throw Invalid("ship");
            if (ship.PilotCalls is null || ship.PilotCalls.Any(p=>!portIds.Contains(p.Key) || p.Value<0 || p.Value>state.Day)
                || (ship.PilotOrigin!=""&&!portIds.Contains(ship.PilotOrigin)) || ship.PilotLastDecision< -1
                || ship.PilotLastDecision>state.Day) throw Invalid("pilot");
            if (ship.Path is null || ship.LegDay < 0) throw Invalid("passage");
            if (ship.Port != "")
            {
                if (ship.Path.Count != 0 || ship.LegDay != 0 || ship.Origin != "" || ship.Destination != "" || ship.Duration != 0)
                    throw Invalid("docked-passage");
            }
            else
            {
                string? previousEnd = null;
                long days = 0;
                for (int i = 0; i < ship.Path.Count; i++)
                {
                    var leg = ship.Path[i];
                    // Only the first remaining leg can start at a mid-sea coordinate (after diversion).
                    if (leg is null || !lanes.Contains((leg.A,leg.B)) || leg.Days <= 0 ||
                        leg.Start is < 0 or > Span || leg.End is not (0 or Span) || leg.Start == leg.End)
                        throw Invalid("passage-leg");
                    string? start = leg.Start == 0 ? leg.A : leg.Start == Span ? leg.B : null;
                    if (i > 0 && start != previousEnd) throw Invalid("passage-gap");
                    previousEnd = leg.End == 0 ? leg.A : leg.B;
                    days += leg.Days;
                }
                if (ship.Path.Count == 0 || ship.LegDay >= ship.Path[0].Days || previousEnd != ship.Destination ||
                    days - ship.LegDay != ship.Remaining || ship.Remaining > ship.Supplies)
                    throw Invalid("passage-timing");
            }
            foreach (var purchase in ship.Purchased)
            {
                var ids = purchase.Key.Split('/');
                if (ids.Length != 2 || !portIds.Contains(ids[0]) || !goodIds.Contains(ids[1]) || purchase.Value < 0) throw Invalid("window");
            }
            CheckQuotes(ship.Known);
        }
        int day = -1;
        foreach (var entry in state.Ledger)
        {
            if (entry is null || entry.Day < day || entry.Day > state.Day || !state.Ships.ContainsKey(entry.Actor))
                throw Invalid("ledger");
            day = entry.Day;
        }
        day = -1;
        foreach (var m in state.Meetings)
        {
            if (m is null || m.Day < day || m.Day > state.Day || !state.Ships.ContainsKey(m.First) || !state.Ships.ContainsKey(m.Second))
                throw Invalid("meeting");
            day = m.Day;
        }
    }
}
