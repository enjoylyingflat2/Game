using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Voyage.Core;

public sealed partial class FreeVoyage
{
    // Separate from World/SaveArea: the ordinary simulation's actor roster and save validation stay unchanged.
    // Increment this when a rules release cannot replay a prior saved trip with the same result.
    private const int DockSaveVersion=1, MaxDockSteps=16_000, MaxDockDays=5_850, MaxDockBytes=2_097_152;
    private readonly string dockCatalogText,dockCatalogHash;
    private readonly List<DockStep> dockSteps=new();
    private bool dockStepLimit;
    private sealed record DockStep(string Kind,string Target,int Quantity);
    private sealed record DockPayload(int Version,string CatalogHash,int Seed,int Day,DockStep[] Steps,string State,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? Origin=null);
    private sealed record DockEnvelope(DockPayload Payload,string Checksum);
    private static readonly JsonSerializerOptions DockJson=new()
    {
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters=true,
        RespectNullableAnnotations=true
    };

    private static string DockHash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string DockChecksum(DockPayload payload)=>DockHash(JsonSerializer.Serialize(payload,DockJson));
    private static string DockPath(string root,bool berthBackup=false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        return Path.Combine(Path.GetFullPath(root),"free-voyage",berthBackup?"slot-berth-backup.json":"slot-dock.json");
    }

    private void RememberDockStep(string kind,string target="",int quantity=0)
    {
        if(dockSteps.Count>=MaxDockSteps||target.Length>128){dockStepLimit=true;return;}
        dockSteps.Add(new(kind,target,quantity));
    }

    private static bool ValidCourierAction(string action)=>action is "ask-route" or "accept" or "decline" or "deliver" or "return" or "talk";
    partial void RecordCourierChoice(string action)
    {
        if(ValidCourierAction(action))RememberDockStep("courier-letter",action);
    }

    // Do not capture any live foreign market as player intel. The World digest pins the actual
    // account/ship/market/clock/stream state; the rest is the personally carried FreeVoyage book.
    private string BaseDockDigest()=>DockHash(JsonSerializer.Serialize(new {
        Rules=world.Hash(), Visits=visits, Selected=selectedBuyer, LastEvent, LastEncounter,
        LastOfferResult, Papers=papers.Values.OrderBy(o=>o.Buyer,StringComparer.Ordinal).ToArray(),
        Missed=notedExpiry.Order(StringComparer.Ordinal).ToArray(), DockPapers=dockPapers, Courier=courierBook
    },DockJson));

    private string CurrentDockDigest()
    {
        string digest=linJoinedDay is int day
            ?DockHash(BaseDockDigest()+":lin:"+day.ToString(System.Globalization.CultureInfo.InvariantCulture))
            :BaseDockDigest();
        if(tideBook.Prepared)digest=DockHash(digest+":tide:"+JsonSerializer.Serialize(tideBook,DockJson));
        if(askedCourierDay is int opened)digest=DockHash(digest+":courier-asked:"+opened.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(surveyed.Count>0)digest=DockHash(digest+":survey:"+JsonSerializer.Serialize(surveyed.Select(x=>new { x.Spot.Id,x.Day }),DockJson));
        if(northChartState!="")digest=DockHash(digest+":north-chart:"+northChartState+":"+northChartDay.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(riverTrip!=null)digest=DockHash(digest+":river-ledger:"+JsonSerializer.Serialize(riverTrip,DockJson));
        if(fittedRig!="")digest=DockHash(digest+":rig:"+fittedRig);
        if(manilaRun!=null)digest=DockHash(digest+":manila-packet:"+JsonSerializer.Serialize(manilaRun,DockJson));
        if(macauDepot.Count>0)digest=DockHash(digest+":macau-depot:"+JsonSerializer.Serialize(macauDepot.OrderBy(x=>x.Key,StringComparer.Ordinal),DockJson));
        return digest;
    }

    public static bool HasDockSave(string root)=>File.Exists(DockPath(root));
    public static bool HasBerthBackup(string root)=>File.Exists(DockPath(root,true));

    private static readonly object BerthLock=new();
    private static Task lastBerthWrite=Task.CompletedTask;

    /// <summary>Capture the arrival on the calling thread; validate and replace only the separate recovery file.</summary>
    public Task QueueBerthBackup(string root)
    {
        var payload=CaptureDock();
        var path=DockPath(root,true);
        string catalog=dockCatalogText;
        lock(BerthLock)
        {
            lastBerthWrite=lastBerthWrite.ContinueWith(previous=>{
                _=previous.Exception; // An earlier failed arrival must not poison the next arrival.
                WriteDockAtomic(path,payload,catalog,null);
            },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
            return lastBerthWrite;
        }
    }

    /// <summary>Save the current docked trip in one separate slot. Never replace it with an unreadable replay.</summary>
    public void SaveAtDock(string root)=>SaveDockAtomic(root,null);

    // A test can simulate interrupted/corrupted writes after the bytes reach disk.
    internal void SaveDockAtomic(string root,Action<string>? afterFlush)=>
        WriteDockAtomic(DockPath(root),CaptureDock(),dockCatalogText,afterFlush);

    private DockPayload CaptureDock()
    {
        if(AtSea)throw new InvalidOperationException("靠港後才能存檔。");
        if(dockStepLimit||world.Day>MaxDockDays)throw new InvalidOperationException("航海存檔已達本版上限。舊存檔未更動。");
        return new DockPayload(DockSaveVersion,dockCatalogHash,world.PilotSeed,world.Day,
            dockSteps.ToArray(),CurrentDockDigest(),Origin==StartingOrigins[0]?null:Origin.Id);
    }

    private static void WriteDockAtomic(string path,DockPayload payload,string catalog,Action<string>? afterFlush)
    {
        var dir=Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(output,new DockEnvelope(payload,DockChecksum(payload)),DockJson);
                output.Flush(flushToDisk:true);
            }
            afterFlush?.Invoke(temp);
            // The canonical payload plus checksum must be the same as generated above, not merely readable JSON.
            var written=ReadDockPayload(temp);
            if(!string.Equals(DockChecksum(written),DockChecksum(payload),StringComparison.Ordinal))
                throw BadDock("寫入內容與本次航程不符");
            // A valid checksum alone would still admit an omitted input if a future feature had
            // forgotten its replay hook. Reconstruct the actual rules and books before replacing.
            _=RestoreDock(written,catalog);
            File.Move(temp,path,overwrite:true);
        }
        finally
        {
            if(File.Exists(temp))File.Delete(temp);
        }
    }

    /// <summary>Replay this catalog's saved trip and verify both its real economy and the private player book.</summary>
    public static FreeVoyage LoadDockSave(string json,string root)=>RestoreDock(ReadDockPayload(DockPath(root)),json);
    public static FreeVoyage LoadBerthBackup(string json,string root)=>RestoreDock(ReadDockPayload(DockPath(root,true)),json);

    private static FreeVoyage RestoreDock(DockPayload payload,string json)
    {
        if(!string.Equals(payload.CatalogHash,DockHash(json),StringComparison.Ordinal))
            throw BadDock("與目前遊戲資料不符");
        var result=new FreeVoyage(json,payload.Seed,payload.Origin);
        foreach(var step in payload.Steps)
        {
            switch(step.Kind)
            {
                case "tick":result.Tick();break;
                case "buy":result.Buy(step.Target,step.Quantity);break;
                case "sell":result.Sell(step.Target,step.Quantity);break;
                case "refill":result.Refill(step.Quantity);break;
                case "course":result.SetCourse(step.Target);break;
                case "select-offer":result.SelectOffer(step.Target);break;
                case "deliver":result.DeliverOffer();break;
                case "courier-letter":result.CourierLetterAction(step.Target);break;
                case "crew":if(!result.RecruitLin())throw BadDock("夥伴上船時機不符");break;
                case "tide-watch":
                    bool planned=step.Target=="prepare"?result.PrepareTideWatch():result.FinishTideWatch(step.Target);
                    if(!planned)throw BadDock("霧潮操船時機不符");
                    break;
                case "survey-watch":if(!result.SurveyWhileAfloat(step.Target))throw BadDock("海圖觀測時機不符");break;
                case "press-sail":if(!result.PressFullSail())throw BadDock("借風快航時機不符");break;
                case "north-chart":if(!result.NorthChartAction(step.Target))throw BadDock("潮冊交付時機不符");break;
                case "hall":result.UpgradeHall();break;
                case "rig":if(!result.InstallRig(step.Target))throw BadDock("船棚改裝時機不符");break;
                case "manila-packet":if(!result.AcceptManilaDispatch(step.Target))throw BadDock("河口快信時機不符");break;
                case "macau-store":if(!result.StoreAtMacau(step.Target,step.Quantity).Ok)throw BadDock("澳門寄貨時機不符");break;
                case "macau-retrieve":if(!result.RetrieveAtMacau(step.Target,step.Quantity).Ok)throw BadDock("澳門取貨時機不符");break;
                case "river-ledger":if(!result.RiverLedgerAction(step.Target))throw BadDock("河埠交易約定時機不符");break;
            }
        }
        if(result.AtSea||result.world.Day!=payload.Day||result.CurrentDockDigest()!=payload.State)
            throw BadDock("航程重播已與存檔不一致");
        return result;
    }

    private static DockPayload ReadDockPayload(string path)
    {
        try
        {
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(input.Length is <1 or >MaxDockBytes)throw BadDock("檔案大小");
            var file=JsonSerializer.Deserialize<DockEnvelope>(input,DockJson)??throw BadDock("檔案空白");
            var p=file.Payload;
            if(p is null||p.Steps is null||p.CatalogHash is null||p.State is null||file.Checksum is null)
                throw BadDock("缺少必要資料");
            if(p.Version!=DockSaveVersion)throw BadDock("版本不同");
            if(!ValidOrigin(p.Origin))throw BadDock("不知道這張出航帳的出身");
            if(p.Day is <FirstFreeSailingDay or >MaxDockDays||p.Steps.Length>MaxDockSteps||
                p.Steps.Count(s=>s?.Kind is ("tick" or "survey-watch" or "press-sail"))!=p.Day-FirstFreeSailingDay||p.Steps.Any(s=>!ValidDockStep(s)))
                throw BadDock("航程資料不完整");
            if(!string.Equals(DockChecksum(p),file.Checksum,StringComparison.Ordinal))throw BadDock("檢查碼錯誤");
            return p;
        }
        catch(JsonException ex){throw BadDock("格式錯誤",ex);}
    }
    private static bool ValidDockStep(DockStep? step)
    {
        if(step==null||step.Target==null||step.Target.Length>128)return false;
        return step.Kind switch {
            "tick" or "deliver" or "press-sail"=>step.Target.Length==0&&step.Quantity==0,
            "refill"=>step.Target.Length==0,
            "buy" or "sell"=>true,  // Failed attempts are replayed too, including their local feedback.
            "course" or "select-offer"=>step.Quantity==0,
            "courier-letter"=>step.Quantity==0&&ValidCourierAction(step.Target),
            "crew"=>step.Quantity==0&&step.Target=="lin",
            "survey-watch"=>step.Quantity==0&&ValidSurveyId(step.Target),
            "north-chart"=>step.Quantity==0&&step.Target is ("leave" or "carry" or "relay"),
            "hall"=>step.Quantity==0&&step.Target.Length==0,
            "rig"=>step.Quantity==0&&step.Target is ("wide" or "light"),
            "manila-packet"=>step.Quantity==0&&step.Target.Length is >=1 and <=32&&step.Target.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'||c=='_'),
            "macau-store" or "macau-retrieve"=>step.Quantity is >=1 and <=MacauDepotCapacity&&step.Target.Length is >=1 and <=32&&step.Target.All(char.IsAsciiLetterOrDigit),
            "river-ledger"=>step.Quantity==0&&step.Target is ("near" or "far" or "drop"),
            "tide-watch"=>step.Quantity==0&&step.Target is ("prepare" or "direct" or "shelter"),
            _=>false
        };
    }
    private static InvalidDataException BadDock(string reason,Exception? detail=null)=>
        new("自由航行存檔無法讀取："+reason,detail);
}
