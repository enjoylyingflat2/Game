using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Voyage.Core;
using Voyage.Data;
using Voyage.Sim;

var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
var pretty = new JsonSerializerOptions(json) { WriteIndented = true };
try
{
    var opt = new Dictionary<string, string>(StringComparer.Ordinal);
    if (args.Contains("--help")) { Console.WriteLine("Voyage.Sim --runs 100 --years 3 --seed 1628 --out artifacts/sim"); return 0; }
    if (args.Length % 2 != 0) throw new ArgumentException("每個參數都要帶值；請用 --help。");
    for (int i = 0; i < args.Length; i += 2)
    {
        if (args[i] is not ("--runs" or "--years" or "--seed" or "--out") || !opt.TryAdd(args[i], args[i + 1]))
            throw new ArgumentException("未知或重複參數：" + args[i]);
    }
    int runs = int.Parse(opt.GetValueOrDefault("--runs","100"), CultureInfo.InvariantCulture);
    int years = int.Parse(opt.GetValueOrDefault("--years","3"), CultureInfo.InvariantCulture);
    int seed = int.Parse(opt.GetValueOrDefault("--seed","1628"), CultureInfo.InvariantCulture);
    if (runs is < 1 or > 10000 || years is < 1 or > 20) throw new ArgumentException("局數限 1–10000，年數限 1–20。");
    _ = checked(seed + runs - 1);
    var dir = Path.GetFullPath(opt.GetValueOrDefault("--out", Path.Combine("artifacts","sim")));
    Directory.CreateDirectory(dir);
    var catalog = Catalog.Parse(WorldResources.DefaultJson());
    var results = new List<RunResult>();
    for (int run = 0; run < runs; run++)
    {
        int s = seed + run;
        var world = new World(catalog,s);
        var fleet = new MerchantFleet(catalog.Ports.Select(p => p.Id), world.Actors,s);
        var audit = new RunAudit();
        using (var file = File.Create(Path.Combine(dir, $"decisions-{s}.jsonl.gz")))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
        using (var log = new StreamWriter(gzip,new UTF8Encoding(false)))
        {
            for (int day = 0; day < years * 365; day++)
            {
                fleet.Act(world, d => { audit.Record(d); log.WriteLine(JsonSerializer.Serialize(d,json)); });
                var tick = world.Apply(new Order("player","tick"));
                if (!tick.Ok) throw new InvalidOperationException(tick.Reason);
            }
        }
        results.Add(audit.Finish(world,catalog,s));
        File.WriteAllText(Path.Combine(dir,$"run-{s}.json"),JsonSerializer.Serialize(results[^1],pretty));
    }
    var withGross = results.Where(r => r.TopRouteGrossShare.HasValue).ToArray();
    var evidence = results.Where(r => r.Stockout != null || r.Outbid != null).Select(r => new {r.Seed, example = r.Stockout ?? r.Outbid}).FirstOrDefault();
    var allGross = results.SelectMany(r => r.RouteGrossCents).GroupBy(r => r.Key)
        .Select(group => new { route=group.Key, grossCents=group.Sum(x => x.Value) })
        .OrderByDescending(x => x.grossCents).ToArray();
    var positiveGross = allGross.Where(p => p.grossCents > 0).Sum(p => p.grossCents);
    var summary = new {
        runs, years, firstSeed=seed, lastSeed=seed+runs-1,
        accounts=results.Sum(r => r.Fleets), failedAccounts=results.Sum(r => r.Failed),
        bankruptcyRate=(decimal)results.Sum(r => r.Failed)/results.Sum(r => r.Fleets),
        maxAssetShare=results.Max(r => r.LargestAssetShare), meanLargestAssetShare=results.Average(r => r.LargestAssetShare),
        maxFirmOnlyShare=results.Max(r => r.LargestFirmShare),
        singleRouteGrossShare=positiveGross>0 ? (decimal?)allGross[0].grossCents/positiveGross : null,
        worstSeedRouteShare=withGross.Length>0 ? (decimal?)withGross.Max(r => r.TopRouteGrossShare!.Value) : null,
        runsWithoutPositiveRoutes=runs-withGross.Length, unvisitedPortRuns=results.Sum(r => r.Unvisited),
        runsWithUnvisitedPort=results.Count(r => r.Unvisited>0),
        decisions=results.Sum(r=>r.Decisions), arrivals=results.Sum(r=>r.Arrivals),
        runsWithRivalry=results.Count(r=>r.Outbid!=null||r.Stockout!=null), runsWithStockRefusal=results.Count(r=>r.Stockout!=null),
        routeGross=allGross, competition=evidence
    };
    var report = JsonSerializer.Serialize(summary, pretty);
    File.WriteAllText(Path.Combine(dir,"summary.json"),report);
    Console.WriteLine(report);
    // Do not confuse successful execution with successful gameplay acceptance.
    if (evidence == null) { Console.Error.WriteLine("未觀察到可對帳的搶貨；保留結果，不算通過驗收。"); return 2; }
    return 0;
}
catch (Exception e) { Console.Error.WriteLine(e.ToString()); return 1; }
