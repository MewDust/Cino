using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace DrawPre;

public sealed record SessionReport
{
    public int SchemaVersion { get; init; } = 6;
    public string PluginVersion { get; init; } = "0.1.0.22";
    public string PlayerDataPolicy { get; init; } = "玩家侧不记录技能及独立实体/位置事件，只保留匿名点名、连线、状态/Buff；怪物技能目标列表、附带实体快照和原始参数中的玩家引用原样保留。";
    public string Label { get; init; } = "";
    public required ClockStamp Start { get; init; }
    public ClockStamp? End { get; init; }
    public uint TerritoryId { get; init; }
    public string StopReason { get; init; } = "";
    public long EventCount { get; init; }
    public long CaptureDropped { get; init; }
    public long WriterDropped { get; init; }
    public long ObservationFailures { get; init; }
    public bool DetectedDataLoss => CaptureDropped > 0 || WriterDropped > 0 || ObservationFailures > 0;
    public Dictionary<string, string> Capabilities { get; init; } = [];
    public SkillSummary[] Skills { get; init; } = [];
    public EntityInfo[] Entities { get; init; } = [];
    public EObjDraft[] EObjs { get; init; } = [];
    public DraftStatus[] Statuses { get; init; } = [];
    public DraftEnvironment[] Environments { get; init; } = [];
    public HelperRoleSummary[] Helpers { get; init; } = [];
    public EnvironmentRangeLayout[] EnvironmentRanges { get; init; } = [];
    public AppearanceRange[] AppearanceRanges { get; init; } = [];
    public RotationSequence[] RotationSequences { get; init; } = [];
    public CastFacingRelation[] CastFacingRelations { get; init; } = [];
    public GroundFireSequence[] GroundFireSequences { get; init; } = [];
    public DraftPhase[] Phases { get; init; } = [];
    public bool HasWeatherContext { get; init; }
    public string[] Notes { get; init; } =
    [
        "技能记录已排除玩家及其所有物释放的技能、Action表标记的玩家技能和普通攻击；过滤同时作用于时间线及技能汇总。",
        "点名、连线和Buff的顶层玩家引用使用Player_XX，未解析引用使用Entity_XX；编号映射仅存内存。",
        "NPC技能保留完整目标列表、逐目标原始效果和附带的玩家目标快照；非玩家实体快照及原始参数中的玩家ID/名称不做删除或替换。playerTargetCount仅是附加计数。",
        "技能形状与长宽是客户端 Action 表候选，未测量服务器判定边界。未知值为 null。",
        "扇形全角度可由gl_fan/er_gl_fan/bl_fan等标准Omen命名解析，angleBasis保留资源依据；未知或冲突角度不自动绘制。",
        "ReplayMs在单位校准后才输出毫秒；Playback保留原始读数和倍率。EncounterMs为连续机制时钟，校准前按观测间隔、暂停及倍速推进；均不宣称等于服务器快照时间。",
        "OmenDelayRaw是读条包原始字节，不把未经确认的单位或参考脚本固定时间写成实际预兆延迟。",
        "实体移动/状态/已有连线按框架采样；短于采样间隔的变化可能漏过。生成包独立记录。",
        "头标 Id 保留原始值，不按首个头标自动归一化。ActorControl 原始参数也保留。",
        "MapId/WeatherId记录当前地图和有效天气；仅同地图天气实际变化才分P，无变化不分P，回放跳转不算切P。旧记录缺少天气时不猜阶段。",
        "Source/Target优先使用原生读条/效果/ActorControl即时对象快照；对象未找到时回退采样。效果朝向优先保留包内RotationInt，避免回调对象朝向滞后。",
        "Helpers汇总按DataId列出直接技能来源、出现范围及环境交换连线候选和证据；helpers.csv不按名称猜作用，预加载实体不等于已激活。",
        "EffectPosition 可能为占位坐标，不能无条件当成 AOE 中心。",
        "使用当前客户端表解释回放，不保证跨版本技能数据一致。",
        "开始记录前已发生的头标等瞬时事件无法追溯；回跳会建立新分段。",
        "EObj范围来自关联技能；物件HitboxRadius和ModelScale不等于AOE范围。空间邻近仅是候选。",
    ];
}

public sealed class SessionWriter
{
    private readonly Channel<TimelineEvent> channel;
    private readonly Task worker;
    private long dropped;
    private readonly IDisposable retentionLease;
    public string DirectoryPath { get; }
    public long Dropped => Interlocked.Read(ref dropped);
    public Exception? Error { get; private set; }

    public SessionWriter(string root, string label)
    {
        var safe=ExportNames.Safe(label);
        var stem=$"{safe}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}";
        DirectoryPath=Path.Combine(root,stem);
        for(var n=2;Directory.Exists(DirectoryPath);n++)DirectoryPath=Path.Combine(root,stem+$"（{n}）");
        retentionLease=RecordingRetention.Protect(DirectoryPath);
        try
        {
        Directory.CreateDirectory(DirectoryPath);
        // Verify that the destination is writable before reporting a recording as started.
        File.WriteAllText(Path.Combine(DirectoryPath, "recording.json"),
            "{\"producer\":\"DrawPre\",\"state\":\"recording\",\"note\":\"session.json is written after successful finalization\"}");
        channel = Channel.CreateBounded<TimelineEvent>(new BoundedChannelOptions(32768)
        { SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.Wait });
        worker = Task.Run(WriteEvents);
        }
        catch{retentionLease.Dispose();throw;}
    }

    public bool Write(TimelineEvent observation)
    {
        if (channel.Writer.TryWrite(observation)) return true;
        Interlocked.Increment(ref dropped);
        return false;
    }

    public Task Complete(SessionReport report)
    {
        channel.Writer.TryComplete();
        return FinalizeFiles();

        async Task FinalizeFiles()
        {
            try
            {
                await worker.ConfigureAwait(false);
                report = report with { WriterDropped = Dropped };
                await File.WriteAllTextAsync(Path.Combine(DirectoryPath, "session.json"),
                    JsonSerializer.Serialize(report, JsonFormat.Pretty)).ConfigureAwait(false);
                using var csv = Csv("skills.csv");
                CsvLine(csv, "ActionType", "ActionId", "ActionIdHex", "中文名", "名称语言", "形状候选", "长度候选米", "全宽候选米",
                    "半径候选米", "内半径候选米", "全角度候选度", "角度依据", "角度冲突", "CastType", "EffectRange原值", "XAxisModifier原值", "目标选择距离原值",
                    "OmenId", "OmenPath", "OmenAllyPath", "OmenAltId", "OmenAltPath", "OmenAltAllyPath", "读条次数", "效果包次数", "目标条目数", "首次ElapsedMs", "末次ElapsedMs", "来源", "范围依据", "备注");
                foreach (var stat in report.Skills.OrderBy(s => s.Action.ActionType).ThenBy(s => s.Action.Id))
                {
                    var a = stat.Action; var s = a.Shape;
                    CsvLine(csv, a.ActionType, a.Id, Ids.Hex(a.Id), a.NameZh, a.NameLanguage, s.Shape,
                        Candidates(stat.LengthCandidates, s.Length), Candidates(stat.WidthCandidates, s.Width), Candidates(stat.RadiusCandidates, s.Radius),
                        s.InnerRadius, s.AngleDegrees, s.AngleBasis, s.AngleConflict, a.CastType, a.EffectRangeRaw,
                        a.XAxisModifierRaw, a.TargetSelectionRangeRaw, a.OmenId, a.OmenPath, a.OmenAllyPath,
                        a.OmenAltId, a.OmenAltPath, a.OmenAltAllyPath, stat.Casts, stat.EffectPackets,
                        stat.TargetEntries, stat.FirstMs, stat.LastMs, string.Join(";", stat.SourceIds), s.Basis, s.Note);
                }
                using var mechanisms = Csv("mechanics.csv");
                using var helperCsv=Csv("helpers.csv");
                CsvLine(helperCsv,"DataId","名称","作用/候选","直接来源技能ID","前置信号连线ID","对应范围技能ID","关联样本","依据");
                foreach(var helper in report.Helpers) CsvLine(helperCsv,helper.DataId,helper.Name,string.Join(";",helper.Roles),
                    string.Join(";",helper.ActionIds),string.Join(";",helper.TetherIds),string.Join(";",helper.RelatedRangeIds),helper.RelationSamples,helper.Evidence);
                CsvLine(mechanisms,"类型","数字ID/Index","中文名","KDY事件","KDY条件","增加/次数","刷新","移除","剩余秒数采样","Param/原生参数","首次ElapsedMs","末次ElapsedMs");
                foreach (var st in report.Statuses)
                    CsvLine(mechanisms,"Buff",st.Id,st.NameZh,"StatusAdd/StatusRemove",$"StatusID:{st.Id}",st.Adds,st.Refreshes,st.Removes,
                        string.Join(";",st.RemainingSeconds),string.Join(";",st.Params),st.FirstElapsedMs,st.LastElapsedMs);
                foreach (var en in report.Environments)
                    CsvLine(mechanisms,"EnvControl",en.Data.Index,"","EnvControl",$"Index:{en.Data.Index}",en.Count,null,null,null,
                        JsonSerializer.Serialize(en.Data,JsonFormat.Compact),en.FirstElapsedMs,en.LastElapsedMs);
                // Keep a conspicuous status file even for data-loss or partial-hook recordings.
                await File.WriteAllTextAsync(Path.Combine(DirectoryPath, "recording.json"),
                    JsonSerializer.Serialize(new { producer="DrawPre",state = "finished", detectedDataLoss = report.DetectedDataLoss,
                        report.CaptureDropped, report.WriterDropped, report.ObservationFailures }, JsonFormat.Pretty)).ConfigureAwait(false);
            }
            catch (Exception ex) { Error = ex; throw; }
            finally{retentionLease.Dispose();}
        }
    }

    private async Task WriteEvents()
    {
        try
        {
            using var json = new StreamWriter(Path.Combine(DirectoryPath, "events.jsonl"), false, new UTF8Encoding(false));
            using var timeline = Csv("events.csv");
            using var entities = Csv("entities.csv");
            using var markers = Csv("markers.csv");
            using var tethers = Csv("tethers.csv");
            using var eobjs = Csv("eobjs.csv");
            using var eobjRanges = Csv("eobj_ranges.csv");
            CsvLine(eobjs,"Sequence","Segment","ReplayMs","Type","EntityKey","EntityId","GameObjectId","DataId","名称","LayoutId","GimmickId","EventState","X","Y","Z","Rotation","物件判定圈非AOE半径","模型缩放非AOE半径","原始参数");
            CsvLine(eobjRanges,"Sequence","Segment","ReplayMs","EObjDataId","EObj名称","技能ID","技能中文名","关联依据","直接关联","距离","物件状态","形状","长度","全宽","半径","内半径","角度","备注");
            CsvLine(timeline, "Sequence", "Segment", "ElapsedMs", "ReplayMs", "Type", "来源实体/匿名引用", "目标实体/匿名引用", "ActionId", "中文名", "Id", "Slot", "地图ID", "天气ID", "详情JSON");
            CsvLine(entities, "Sequence", "Segment", "ReplayMs", "Type", "EntityKey", "EntityIdHex", "GameObjectIdHex", "DataId", "DataIdHex", "NameId", "中文名", "Kind", "X", "Y", "Z", "Rotation", "HitboxRadius", "来源");
            CsvLine(markers, "Sequence", "Segment", "ReplayMs", "Id十进制", "Id十六进制", "目标匿名编号/非玩家实体", "非玩家目标名", "原始参数（保留玩家引用）");
            CsvLine(tethers, "Sequence", "Segment", "ReplayMs", "Type", "Id十进制", "Id十六进制", "Slot", "来源实体/匿名编号", "目标实体/匿名编号", "原始参数（保留玩家引用）", "备注");
            var sinceFlush = 0;
            var lastFlush = Environment.TickCount64;
            // At most a one-second idle wait keeps a partial session readable after a crash.
            Task<bool>? available = null;
            while (true)
            {
                available ??= channel.Reader.WaitToReadAsync().AsTask();
                if (await Task.WhenAny(available, Task.Delay(1000)).ConfigureAwait(false) != available)
                {
                    Flush();
                    continue;
                }
                if (!await available.ConfigureAwait(false)) break;
                available = null;
                while (channel.Reader.TryRead(out var e))
                {
                    var serialized = JsonSerializer.Serialize(e, JsonFormat.Compact);
                    json.WriteLine(serialized);
                    CsvLine(timeline, e.Sequence, e.Segment, e.ElapsedMs, e.ReplayMs, e.Type, e.SourceId, e.TargetId,
                        e.Action?.Id, e.Action?.NameZh, e.Id, e.Slot, e.MapId, e.WeatherId, serialized);
                    if (e.Entity is { } entity)
                        CsvLine(entities, e.Sequence, e.Segment, e.ReplayMs, e.Type, entity.Key, entity.EntityId,
                            entity.GameObjectId, entity.DataId, Ids.Hex(entity.DataId), entity.NameId, entity.Name, entity.Kind,
                            entity.Position?.X, entity.Position?.Y, entity.Position?.Z, entity.Rotation, entity.HitboxRadius, entity.Observation);
                    if (e.Entity is { IsEObj: true } eo)
                        CsvLine(eobjs,e.Sequence,e.Segment,e.ReplayMs,e.Type,eo.Key,eo.EntityId,eo.GameObjectId,eo.DataId,eo.Name,
                            eo.LayoutId,eo.GimmickId,eo.EventState,eo.Position?.X,eo.Position?.Y,eo.Position?.Z,eo.Rotation,
                            eo.HitboxRadius,eo.ModelScale,JsonSerializer.Serialize(e.Parameters));
                    if (e.EObjRange is { } er)
                        CsvLine(eobjRanges,e.Sequence,e.Segment,e.ReplayMs,er.Object.DataId,er.Object.Name,er.Action.Id,er.Action.NameZh,
                            er.Association,er.DirectAssociation,er.Distance,er.ActiveState,er.Range.Shape,er.Range.Length,er.Range.Width,
                            er.Range.Radius,er.Range.InnerRadius,er.Range.AngleDegrees,er.Note);
                    if (e.Type == "TargetIcon")
                        CsvLine(markers, e.Sequence, e.Segment, e.ReplayMs, e.Id, e.Id.HasValue ? Ids.Hex(e.Id.Value) : null,
                            e.TargetId, e.Target?.Name, JsonSerializer.Serialize(e.Parameters));
                    if (e.Type.StartsWith("Tether", StringComparison.Ordinal))
                        CsvLine(tethers, e.Sequence, e.Segment, e.ReplayMs, e.Type, e.Id, e.Id.HasValue ? Ids.Hex(e.Id.Value) : null,
                            e.Slot, e.SourceId, e.TargetId, JsonSerializer.Serialize(e.Parameters), e.Note);
                    if (++sinceFlush >= 256 || Environment.TickCount64 - lastFlush >= 1000) Flush();
                }
            }
            Flush();
            void Flush()
            {
                json.Flush(); timeline.Flush(); entities.Flush(); markers.Flush(); tethers.Flush(); eobjs.Flush(); eobjRanges.Flush();
                sinceFlush = 0; lastFlush = Environment.TickCount64;
            }
        }
        catch (Exception ex) { Error = ex; channel.Writer.TryComplete(ex); throw; }
    }

    private StreamWriter Csv(string name) => new(Path.Combine(DirectoryPath, name), false, new UTF8Encoding(true));
    public static string Candidates(HashSet<float> values, float? fallback) => values.Count > 0
        ? string.Join(";", values.Order().Select(x => x.ToString("0.###", CultureInfo.InvariantCulture)))
        : fallback?.ToString("0.###", CultureInfo.InvariantCulture) ?? "";
    public static void CsvLine(TextWriter writer, params object?[] values) => writer.WriteLine(string.Join(",", values.Select(value =>
    {
        var s = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        // Prevent spreadsheet formulas from executable labels imported from the game or user session title.
        if (value is string && s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    })));
}
