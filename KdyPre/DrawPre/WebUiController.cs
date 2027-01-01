using System.Text.Json;

namespace DrawPre;

internal sealed record UiCommand
{
    public string Page { get; init; }="overview";
    public string Text { get; init; }="";
    public string Source { get; init; }="";
    public string DataRevision { get; init; }="";
    public bool AcceptDelta { get; init; }
    public long Sequence { get; init; }
    public uint ActionId { get; init; }
    public byte ActionType { get; init; }
    public DraftOptions? Draft { get; init; }
    public UiSettings? Settings { get; init; }
}

internal sealed record UiSettings(bool AutoStartReplay,bool RecordPositions,bool RecordStatuses,int PositionIntervalMs,string ExportDirectory);

// All calls are dispatched on the framework thread by the window host. The page
// receives value snapshots, never live object-table instances or native addresses.
internal sealed class WebUiController(Recorder recorder,Func<Dictionary<string,string>> capabilities,Func<long> nativeFailures,Configuration config,
    Func<string> status,Func<ClockStamp?> stamp,Action<string> start,Action stop,Action<string> mark,
    Action folder,Action saveConfig,Action<DraftOptions,string> generateDraft,Func<string> draftStatus,
    Action draftFolder,Func<string> exportRoot,Action clear)
{
    private string skillSession="",skillSnapshotRevision="";
    private readonly Dictionary<ulong,long> skillRowVersions=[];

    public object Invoke(string command,UiCommand request)
    {
        switch(command)
        {
            case "snapshot": return Snapshot(request.Page,request.DataRevision,request.AcceptDelta);
            case "detail": return recorder.Recent.FirstOrDefault(e=>e.Sequence==request.Sequence)
                ?? throw new InvalidDataException("此事件已移出界面缓存，完整数据可在 events.jsonl 中查看。");
            case "skillDetail": return recorder.Skills.FirstOrDefault(s=>s.Action.Id==request.ActionId&&s.Action.ActionType==request.ActionType)
                ?? throw new InvalidDataException("此技能已不在当前场次中。");
            case "start": start(Text(request.Text,160,"记录标题")); break;
            case "stop": stop(); break;
            case "clear": clear();skillSession=skillSnapshotRevision="";skillRowVersions.Clear();break;
            case "mark": mark(Text(request.Text,300,"标记")); break;
            case "folder": folder(); break;
            case "draftFolder": draftFolder(); break;
            case "draft":
                var options=request.Draft??throw new InvalidDataException("缺少草稿设置。");
                if(options.TerritoryOverride>ushort.MaxValue || !float.IsFinite(options.RaidwideRadiusThreshold) || options.RaidwideRadiusThreshold<0 || options.RaidwideRadiusThreshold>1000)
                    throw new InvalidDataException("请检查区域ID和全场半径阈值。");
                generateDraft(options with {ScriptName=Text(options.ScriptName,256,"脚本名"),Author=Text(options.Author,128,"作者"),
                    SkillFilter=Text(options.SkillFilter,2048,"技能筛选"),GeometryRulesPath=Text(options.GeometryRulesPath,2048,"修订路径"),
                    RaidwideSkillFilter=Text(options.RaidwideSkillFilter,2048,"全场技能筛选")},Text(request.Source,2048,"记录路径"));
                break;
            case "settings":
                var settings=request.Settings??throw new InvalidDataException("缺少设置。");
                if(settings.PositionIntervalMs is <100 or >5000) throw new InvalidDataException("采样间隔应为100至5000毫秒。");
                var path=Text(settings.ExportDirectory,2048,"导出路径").Trim();
                if(path.Length>0) path=Path.GetFullPath(path);
                config.AutoStartReplay=settings.AutoStartReplay; config.RecordPositions=settings.RecordPositions;
                config.RecordStatuses=settings.RecordStatuses; config.PositionIntervalMs=settings.PositionIntervalMs;
                config.ExportDirectory=path; saveConfig(); break;
            case "recordings": return Recordings();
            default: throw new InvalidDataException("未知界面操作。");
        }
        return new { accepted=true,status=status(),draftStatus=draftStatus() };
    }

    private static string Text(string? value,int maximum,string name)
    {
        value??="";
        if(value.Length>maximum || value.Contains('\0')) throw new InvalidDataException(name+"过长或含无效字符。");
        return value;
    }

    private object SkillRows(string revision,string? knownRevision,bool acceptDelta,out bool delta)
    {
        delta=acceptDelta&&!string.IsNullOrEmpty(knownRevision)&&knownRevision==skillSnapshotRevision&&skillSession==recorder.LastDirectory;
        if(!delta)skillRowVersions.Clear();
        var rows=new List<object>();
        foreach(var s in recorder.Skills.OrderBy(s=>s.Action.Id))
        {
            var key=((ulong)s.Action.ActionType<<32)|s.Action.Id;
            var rowRevision=(long)s.Casts+s.EffectPackets;
            if(!delta||!skillRowVersions.TryGetValue(key,out var previous)||previous!=rowRevision)
                rows.Add(new {action=new {s.Action.Id,s.Action.ActionType,s.Action.NameZh,s.Action.CastType,s.Action.Shape},
                    s.Casts,s.EffectPackets,s.LengthCandidates,s.WidthCandidates,s.RadiusCandidates});
            skillRowVersions[key]=rowRevision;
        }
        skillSession=recorder.LastDirectory;skillSnapshotRevision=revision;
        return rows;
    }

    private object Snapshot(string page,string? knownRevision,bool acceptDelta)
    {
        var now=stamp();
        // Skills change only on casts/effects, independently from entity motion.
        // LastDirectory distinguishes sessions when revision counters reset.
        var conditional=page is "skills" or "events" or "mechanics" or "helpers" or "eobjs";
        var revision=page=="skills"?recorder.SkillRevision:recorder.EventCount;
        var dataRevision=conditional?$"{page}:{recorder.LastDirectory}:{revision}":"";
        var dataUnchanged=conditional&&knownRevision==dataRevision;
        var dataDelta=false;
        object? data=dataUnchanged?null:page switch
        {
            "skills" => SkillRows(dataRevision,knownRevision,acceptDelta,out dataDelta),
            "events" or "mechanics" => recorder.Recent.Where(e=>page=="events" || e.Type=="TargetIcon" || e.Type.StartsWith("Tether",StringComparison.Ordinal) ||
                e.Type.StartsWith("Status",StringComparison.Ordinal) || e.Entity!=null || e.Type=="EnvControl").Take(600)
                .Select(e=>new {e.Sequence,e.Segment,e.ReplayMs,e.Type,e.Id,e.SourceId,e.TargetId,
                    action=e.Action==null?null:new {e.Action.Id,e.Action.NameZh},
                    entity=e.Entity==null?null:new {e.Entity.Name,e.Entity.DataId},
                    source=e.Source==null?null:new {e.Source.Name,e.Source.DataId},
                    target=e.Target==null?null:new {e.Target.Name,e.Target.DataId},
                    note=e.Note is {Length:>256}?e.Note[..256]+"…":e.Note,e.Environment}).ToArray(),
            "helpers" => recorder.HelperSnapshot(refresh:true),
            "eobjs" => recorder.EObjSnapshot(),
            "interfaces" => capabilities().Select(kv=>new {name=kv.Key,state=kv.Value}).ToArray(),
            _ => null,
        };
        return new { version=typeof(WebUiController).Assembly.GetName().Version?.ToString()??"",status=status(),draftStatus=draftStatus(),
            isRecording=recorder.IsRecording,lastDirectory=recorder.LastDirectory,defaultTitle=recorder.SuggestedTitle(now),sessionLabel=recorder.Label,
            canClear=recorder.IsRecording||recorder.EventCount>0||recorder.LastDirectory.Length>0,
            playback=new {inReplay=now?.InReplay??false,replayMs=now?.ReplayMs,paused=now?.Paused??false,speed=now?.Speed??1,title=now?.ReplayTitle??""},
            counts=new {events=recorder.EventCount,skills=recorder.Skills.Count,entities=recorder.EntityCount,live=recorder.LiveEntityCount,
                dropped=recorder.Dropped,failures=recorder.ProcessingFailures,nativeFailures=nativeFailures(),
                draftSkills=recorder.DraftSkillCount,eobjs=recorder.DraftEObjCount,mechanics=recorder.DraftMechanicCount},
            settings=new UiSettings(config.AutoStartReplay,config.RecordPositions,config.RecordStatuses,config.PositionIntervalMs,config.ExportDirectory),
            recent=page=="overview" ? recorder.Recent.Take(6).Select(e=>new {e.Sequence,e.ReplayMs,e.Type,id=e.Action?.Id??e.Id,name=e.Action?.NameZh??e.Note??""}).ToArray() : null,
            page,data,dataRevision,dataUnchanged,dataDelta,deltaBaseRevision=dataDelta?knownRevision:null };
    }

    private object Recordings()
    {
        var root=exportRoot();
        if(!Directory.Exists(root)) return Array.Empty<object>();
        return new DirectoryInfo(root).EnumerateDirectories().OrderByDescending(d=>d.LastWriteTimeUtc).Take(40)
            .Select(d=>new {name=d.Name,path=d.FullName,saved=File.Exists(Path.Combine(d.FullName,"session.json")),modified=d.LastWriteTimeUtc}).ToArray();
    }

    public static JsonElement Serialize(object value) => JsonSerializer.SerializeToElement(value,JsonFormat.Compact);
}
