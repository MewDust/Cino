using System.Globalization;
using System.Text;
using System.Text.Json;

namespace DrawPre;

public sealed record DraftPlan(DraftSkill Evidence, string DrawType, string Anchor, float? Length, float? Width,
    float? Radius, float? InnerRadius, float? AngleDegrees, int FallbackDurationMs, int ExtraDurationMs, string[] Missing)
{
    public bool HasDrawing => Missing.Length == 0;
    public bool ExcludedAsRaidwide { get; init; }
    public bool SnapshotPosition { get; init; }
    public bool FollowOwnerRotation { get; init; }
    public string RuleEvidence { get; init; } = "";
    public string FacingMode { get; init; } = "Cast";
    public float RotationOffsetDegrees { get; init; }
    public Point? Offset { get; init; }
    public string? WaveGroup { get; init; }
    public bool MaximumEnvelope { get; init; }
    public int WarningDelayMs { get; init; }
    public int? WarningDurationMs { get; init; }
    public bool ConcurrentRanges { get; init; }
    public uint[] SourceDataIds { get; init; } = [];
    public string AnchorEvidence { get; init; } = "";
}

public sealed record DraftCode(string Source, string FileName, DraftPlan[] Plans, string[] Notes);
public sealed record DraftExportResult(string ScriptPath, string DetailsPath, int SkillCount, int DrawingCount);

public static partial class KdyDraftGenerator
{
    public static DraftCode Generate(DraftSession session, DraftOptions options)
    {
        options = DraftRules.Load(options);
        var selected = session.Skills.Where(s => KdyDraftCapture.Matches(s.Action, options.SkillFilter)).ToArray();
        if (selected.Length == 0 && session.EObjs.Length == 0 && session.Statuses.Length == 0 && session.Environments.Length == 0
            && session.MarkerIds.Length == 0 && session.TetherIds.Length == 0) throw new InvalidOperationException("已有记录中没有匹配的技能、EObj或机制信号。");
        var plans = selected.Select(s=>Plan(s,options)).ToArray();
        var sequenceFollows=RotationPlans(session,options).Select(r=>r.Sequence.FollowActionId).ToHashSet();
        var groundFireIds=GroundFirePlans(session,options).SelectMany(r=>new[] {r.Sequence.SeedAction.Id,r.Sequence.FollowAction.Id}).ToHashSet();
        var waveGroups = BuildWaveGroups(plans);
        var guid = options.ScriptGuid == Guid.Empty ? Guid.NewGuid() : options.ScriptGuid;
        var className = "DrawPreDraft_" + guid.ToString("N");
        var prefix = "DrawPre_" + guid.ToString("N") + "_";
        var territories = options.TerritoryOverride > 0 ? new[] { options.TerritoryOverride }
            : selected.SelectMany(s => s.Territories).Where(x => x > 0).Distinct().Order().ToArray();
        if (territories.Length == 0) territories = session.Territories.Where(x => x > 0).Distinct().Order().ToArray();
        var notes = new List<string>(session.Notes)
        {
            "按已经记录到的片段生成，不表示覆盖整场；玩家技能和普通攻击沿用过滤规则。",
            "绘制尺寸来自客户端表候选；锚点按本场样本推定，需逐技能核对跟随/快照和实际判定。",
            "扇形全角度可由标准Omen资源命名解析，注释保留路径依据；未知或冲突角度仍保留TODO。",
            "范围修订仅按数字技能ID应用并保留作者依据；位置锁定、Owner随动与朝向模式可按技能单独修订。",
            "无独立读条的技能默认保留TODO；同实例、固定原点、稳定步进/间隔及方向头标共同证明的连续旋转可按前一轮结算预警下一轮。",
            "普通AOE到读条结束即销毁，不叠加效果包延迟；取消读条、来源移除和重置也清图。",
            "同组只展示当前最早结束的一波，同波次可同时显示；不把多波并集当成单次全场AOE。",
            "机制范围修订可声明证据支持的最终最大危险包络（起手即绘制，不模拟范围增长），也可设置每个helper的后段预警延迟、寿命和允许重叠策略。",
            "已确认的步进地火例外：从本次读条起点和朝向提前显示整条已观测路径；每次实际判定只清理该来源的对应一格，不套普通分波隐藏后续落点。",
            "跨ID自动分组需重复的同类不同来源、有效且重叠的读条证据；取消读条不作为波次依据。",
            "OmenDelay保留原始字节供核对，不据未确认单位套用固定预兆延迟；不读取本机脚本补参数。",
            "明确关联的实体出现、环境盘面显现及helper连线可提前显示本场范围候选；短读条接管，状态撤销或物件结束清图。",
            $"全场过滤：实心圆半径阈值 {Number(options.RaidwideRadiusThreshold)} 米；矩形、扇形、月环不按外半径直接过滤。",
        };
        if (session.Partial || options.MarkAsIncomplete) notes.Add("数据按不完整片段处理；未出现的前置事件、技能和阶段不会自动补齐。");
        foreach (var unused in options.SkillRules.Where(r => selected.All(s => s.Action.Id != r.ActionId)))
            notes.Add($"范围修订技能ID {unused.ActionId} 不在当前技能筛选结果中，不会新增未记录的技能入口。");
        if (territories.Length == 0) notes.Add("区域ID未知，脚本暂限定 territorys:[0]；使用前填写真实区域ID。");
        var title = string.IsNullOrWhiteSpace(options.ScriptName) ? session.Label : options.ScriptName.Trim();
        var author = string.IsNullOrWhiteSpace(options.Author) ? "DrawPre" : options.Author.Trim();
        var b = new StringBuilder();
        void L(string line = "") => b.AppendLine(line);
        L("// DrawPre 生成的粗制 KDY 绘制脚本；此文件供继续编辑。");
        L("// 记录标题：" + Comment(session.Label));
        foreach (var note in notes) L("// " + Comment(note));
        L("// 文字技能ID在本文件中指技能中文名称；同名的不同数字ID分别生成，不合并。");
        L("using System;"); L("using System.Collections.Generic;"); L("using System.Globalization;");
        L("using System.Numerics;"); L("using KodakkuAssist.Script;");
        L("using KodakkuAssist.Module.GameEvent;"); L("using KodakkuAssist.Module.Draw;"); L();
        L("namespace DrawPre.Generated;");
        L($"[ScriptType(name: {Literal(title)}, territorys: [{string.Join(", ", territories.Length == 0 ? [0u] : territories)}],");
        L($"    guid: {Literal(guid.ToString())}, version: \"0.0.0.1\", author: {Literal(author)},");
        L("    note: \"DrawPre 片段数据生成的范围草稿；含 TODO，尺寸和锚点待核对。\")]");
        L($"public sealed class {className} : IDisposable"); L("{");
        L($"    private const string Prefix = {Literal(prefix)};");
        L("    private readonly object _gate = new object();");
        L("    private readonly Dictionary<(ulong Source, uint Action), string> _active = new();");
        L("    private readonly HashSet<(ulong Source, uint Action, string Sequence)> _finished = new();");
        L("    private ScriptAccessory _accessory;"); L("    private long _serial;"); L("    private bool _disposed;"); L();
        L("    [UserSetting(\"启用已生成的基础范围（草稿候选）\")]");
        L("    public bool EnableRanges { get; set; } = true;"); L();
        AppendRuntimeFields(b,session,options);
        AppendPreviewFields(b,session,options);
        AppendRotationFields(b,session,options);
        AppendFacingFields(b,session,options);
        AppendGroundFireFields(b,session,options);
        AppendPhaseFields(b,session);
        L("    public void Init(ScriptAccessory accessory)"); L("    {"); L("        lock (_gate)"); L("        {");
        L("            _accessory = accessory;"); L("            _disposed = false;"); L("            _serial = 0;");
        L("            _active.Clear();"); L("            accessory.Method.RemoveDraw(\"^\" + Prefix + \".*\");");
        L("            _finished.Clear();");
        L("            _pending.Clear(); _eobjDraws.Clear(); _endedEobjs.Clear();");
        L("            if (_frameHandle.Length > 0) accessory.Method.UnregistFrameworkUpdateAction(_frameHandle);");
        L("            _lastNow = double.NaN;");
        L("            _draftClock = new(); _clockEpoch = 0;");
        L("            ResetPreviewStateLocked();");
        L("            ResetDraftPhaseLocked();");
        L("            _frameHandle = accessory.Method.RegistFrameworkUpdateAction(UpdateDraftFrame, onMainThread: true, registrationKey: Prefix + \"Frame\");");
        L("        }"); L("    }");
        foreach (var phaseGroup in plans.GroupBy(p=>PhaseGroup(session,p.Evidence.Action.Id)).OrderBy(g=>g.Min(p=>SkillPhases(session,p.Evidence.Action.Id).DefaultIfEmpty(int.MaxValue).Min())))
        {
        L(); L("    #region " + phaseGroup.Key);
        foreach (var plan in phaseGroup)
        {
            var s = plan.Evidence; var a = s.Action; var name = Name(a);
            var conditions = new List<string> { "ActionId:" + a.Id };
            if (plan.SourceDataIds.Length > 0) conditions.Add(plan.SourceDataIds.Length == 1 ? "SourceDataId:" + plan.SourceDataIds[0] :
                "SourceDataId:regex:^(" + string.Join("|",plan.SourceDataIds) + ")$");
            var conditionCode = string.Join(", ", conditions.Select(Literal));
            L(); L($"    // 数字技能ID：{a.Id}（0x{a.Id:X}）");
            L("    // 文字技能ID（中文名称）：" + Comment(name));
            L("    // 记录中的名称语言：" + Comment(a.NameLanguage));
            L($"    // 本片段观察：读条 {s.Casts} 次，效果包 {s.Effects} 个；来源 DataId：{string.Join(", ", s.SourceDataIds)}。");
            if (s.OmenDelaysRaw.Length > 0) L($"    // OmenDelay原始字节：{string.Join(", ", s.OmenDelaysRaw)}；仅记录，不作为未经确认的绘制延迟。");
            if (s.Windows.Any(w=>w.Cancelled)) L($"    // 本片段有 {s.Windows.Count(w=>w.Cancelled)} 条读条被取消/替代/提前移除；这些样本不参与自动跨ID分波。");
            L($"    // 客户端原值：CastType={a.CastType?.ToString() ?? "未知"}，EffectRange={a.EffectRangeRaw?.ToString() ?? "未知"}，XAxisModifier={a.XAxisModifierRaw?.ToString() ?? "未知"}。");
            L("    // 范围依据：" + Comment(a.Shape.Basis + "；" + a.Shape.Note));
            if (a.Shape.AngleBasis.Length > 0) L("    // 扇形全角度依据：" + Comment(a.Shape.AngleBasis));
            if (plan.RuleEvidence.Length > 0) L("    // 人工范围修订依据：" + Comment(plan.RuleEvidence));
            if (plan.AnchorEvidence.Length > 0) L("    // 锚点依据：" + Comment(plan.AnchorEvidence));
            L($"    private const uint Action_{a.Id} = {a.Id}u; // 中文技能名：{Comment(name)}");
            if (plan.ExcludedAsRaidwide) { L("    // 单次全场AOE：按配置跳过绘制，仅保留ID和名称备注。"); continue; }
            if (s.Casts > 0)
            {
                L($"    [ScriptMethod(name: {Literal(name + " [" + a.Id + "] 读条范围草稿")},");
                L($"        eventType: EventTypeEnum.StartCasting, eventCondition: [{conditionCode}])]");
                L($"    public void Cast_{a.Id}(Event ev, ScriptAccessory accessory)"); L("    {");
                if (plan.HasDrawing)
                {
                    var correctedFacing=plan.FacingMode=="Cast"&&FacingRelations(session,options).Any(r=>r.ActionId==a.Id);
                    L($"        // 推定锚点：{AnchorName(plan.Anchor)}；不写死本次录像坐标或角色实体ID。");
                    L($"        // 本场读条秒数：{string.Join(", ", s.CastSeconds.Select(Number))}；读条结束即销毁，不延长到伤害包到达。");
                    L($"        // 波次候选组：{waveGroups[a.Id]}；同组只显示当前波，具体机制分组可继续编辑。");
                    if (plan.MaximumEnvelope) L($"        // 最大危险包络：按有依据的最终{plan.DrawType}尺寸从起手显示，不模拟中间扩张。修订依据：{Comment(plan.RuleEvidence)}");
                    if (plan.WarningDelayMs > 0 || plan.WarningDurationMs.HasValue)
                        L($"        // 预警时间窗：读条后延迟{plan.WarningDelayMs}ms，活动{(plan.WarningDurationMs.HasValue ? plan.WarningDurationMs.Value.ToString(CultureInfo.InvariantCulture) : "至本次读条截止")}ms。");
                    if (plan.ConcurrentRanges) L("        // 多个helper按来源分别计时，允许危险预警窗口重叠，不进入互斥分波隐藏。");
                    L("        lock (_gate)"); L("        {");
                    L("            if (_disposed || !EnableRanges || ev.SourceId == 0) return;");
                    L("            var now = DraftNowMs(); // 跳转先清理旧代次，再建立本次读条。");
                    L($"            if (!DraftSkillAllowed(Action_{a.Id})) return; // 共用ID保留本场观察到的多个P。");
                    if(groundFireIds.Contains(a.Id)) L("            if (StartGroundFireLocked(ev, accessory, now)) return; // 步进地火独立管理各落点，避免起点重复和整条提前清图。");
                    if (plan.Anchor == "Target") L("            if (ev.TargetId == 0 || ev.TargetId == 0xE0000000) return;");
                    if (plan.SnapshotPosition && plan.Anchor is "Source" or "Target")
                        L($"            if (!TrySnapshotPosition(accessory, ev.{(plan.Anchor == "Source" ? "SourceId" : "TargetId")}, out var lockedPosition)) return;");
                    if (plan.FacingMode is "Target" or "TargetSnapshot") L("            if (ev.TargetId == 0 || ev.TargetId == 0xE0000000) return;");
                    if (plan.FacingMode == "TargetSnapshot") L($"            if (!TrySnapshotFacing(ev, accessory, {Literal(plan.Anchor)}, out var lockedFacing)) return;");
                    if (plan.Anchor == "EffectPosition") L("            if (!TryEventPosition(ev, accessory, out var groundPosition)) return;");
                    if ((plan.DrawType is "Rect" or "Fan" || plan.Offset != null) && plan.FacingMode == "Cast") L("            if (!float.IsFinite(ev.SourceRotation)) return;");
                    L($"            var duration = ReadDurationMs(ev, {plan.FallbackDurationMs});");
                    L("            if (duration <= 0) return;");
                    if(correctedFacing)L("            RegisterCastFacing(ev, accessory, now, duration);");
                    L("            var dp = accessory.Data.GetDefaultDrawProperties();");
                    L($"            dp.Name = BeginDrawLocked(ev.SourceId, Action_{a.Id}, accessory);");
                    if (plan.SnapshotPosition && plan.Anchor is "Source" or "Target")
                    {
                        L("            dp.Owner = 0;"); L("            dp.Position = lockedPosition; // 读条事件时锁定，不随移动重算。");
                    }
                    else if (plan.Anchor == "Source") L("            dp.Owner = ev.SourceId; // 跟随来源，需核对本技能是否应锁定位置。");
                    else if (plan.Anchor == "Target") L("            dp.Owner = ev.TargetId; // 跟随本次读条目标，需核对是否应在快照时锁定。");
                    else
                    {
                        L("            dp.Owner = 0;");
                        L("            dp.Position = groundPosition; // 使用本次事件落点，拒绝未佐证的零坐标占位。");
                    }
                    if (plan.DrawType is "Rect" or "Fan" || plan.Offset != null)
                    {
                        var rotationOffset = Float(plan.RotationOffsetDegrees * MathF.PI / 180);
                        L($"            dp.FixRotation = {(plan.FacingMode is "Owner" or "Target" ? "false" : "true")};");
                        if (plan.FacingMode == "Target") L("            dp.TargetObject = ev.TargetId; // 持续指向本次读条目标。");
                        L(plan.FacingMode switch
                        {
                            "Owner" or "World" or "Target" => $"            dp.Rotation = {rotationOffset}; // 模式：{plan.FacingMode}；角度为偏移。",
                            "TargetSnapshot" => $"            dp.Rotation = lockedFacing + {rotationOffset}; // 开始读条时锁定目标方向。",
                            _ => $"            dp.Rotation = ev.SourceRotation + {rotationOffset}; // 读条时来源面向快照。",
                        });
                    }
                    if (plan.Offset is {} offset) L($"            dp.Offset = new Vector3({Float(offset.X)}, {Float(offset.Y)}, {Float(offset.Z)}); // 显式局部偏移。");
                    if (plan.DrawType == "Rect") L($"            dp.Scale = new Vector2({Float(plan.Width!.Value)}, {Float(plan.Length!.Value)}); // 全宽、长度（米）");
                    else L($"            dp.Scale = new Vector2({Float(plan.Radius!.Value)}); // {(plan.DrawType == "Donut" ? "外半径" : "半径")}（米）");
                    if (plan.DrawType == "Donut")
                    {
                        L($"            dp.InnerScale = new Vector2({Float(plan.InnerRadius!.Value)}); // 内半径（米）");
                        L("            dp.Radian = MathF.PI * 2;");
                    }
                    if (plan.DrawType == "Fan") L($"            dp.Radian = {Float(plan.AngleDegrees!.Value)} * MathF.PI / 180; // 全角度转弧度");
                    L("            dp.Color = accessory.Data.DefaultDangerColor;");
                    L("            dp.Delay = 0;");
                    L("            dp.DestoryAt = int.MaxValue; // 实际寿命由机制时钟逐帧结束，避免回放暂停/慢放时提前消失。");
                    var groupCode=Literal(waveGroups[a.Id])+(waveGroups[a.Id].StartsWith("Manual_",StringComparison.Ordinal) ? "" : " + \"_Data_\" + SourceTypeKey(ev, accessory)");
                    if (plan.ConcurrentRanges) groupCode = $"\"Manual_Concurrent_{a.Id}_\" + ev.SourceId.ToString(\"X\") + \"_\" + _serial.ToString(CultureInfo.InvariantCulture)";
                    var warningDurationCode = plan.WarningDurationMs.HasValue
                        ? plan.WarningDurationMs.Value.ToString(CultureInfo.InvariantCulture)
                        : $"Math.Max(1, duration - {plan.WarningDelayMs})";
                    L($"            QueueAoeLocked(ev.SourceId, Action_{a.Id}, {groupCode}, now, {warningDurationCode}, {plan.WarningDelayMs}, remaining =>");
                    L("            {");
                    L("                dp.DestoryAt = int.MaxValue; // 队列仍按本次读条截止时间销毁，后一波不重置持续时间。");
                    if(correctedFacing)L("                dp.Rotation = ResolveCastFacing(ev.SourceId, ev.SourceRotation);");
                    L($"                accessory.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.{plan.DrawType}, dp);");
                    L(correctedFacing?"            }, () => ResolveCastFacing(ev.SourceId, ev.SourceRotation));":"            });");
                    L("        }");
                }
                else foreach (var missing in plan.Missing) L("        // TODO：" + Comment(missing));
                L("    }");
            }
            L($"    [ScriptMethod(name: {Literal(name + " [" + a.Id + "] 结算" + (plan.HasDrawing ? "清图" : "待补"))},");
            L($"        eventType: EventTypeEnum.ActionEffect, eventCondition: [{conditionCode}])]");
            L($"    public void Effect_{a.Id}(Event ev, ScriptAccessory accessory)"); L("    {");
            if (plan.HasDrawing) L($"        FinishDraw(ev, Action_{a.Id}, accessory); // 使用Sequence去重，再按来源和技能清理。");
            else
            {
                L($"        // 数字技能ID {a.Id}；文字技能ID：{Comment(name)}。");
                L(groundFireIds.Contains(a.Id)?"        // 已确认的步进地火由起手读条提前显示路径；AdvanceGroundFire 按本次来源/落点逐格销毁。这里保留独立读条的缺项说明。":sequenceFollows.Contains(a.Id)?"        // 此ID的连续旋转由 AdvanceRotation 在前一轮结算时绘制下一轮；这里保留独立基础范围的缺项说明。":"        // TODO：结算时才收到此事件；不能把结算后绘图冒充提前预警。");
                foreach (var missing in plan.Missing) L("        // TODO：" + Comment(missing));
            }
            L("    }");
        }
        L("    #endregion");
        }
        if (options.IncludeMechanicStubs)
        {
            AppendMechanicStubs(b, session);
            foreach (var id in session.MarkerIds)
            {
                L(); L($"    // 点名数字ID：{id}（0x{id:X4}）；文字名称：待填写对应机制名称。");
                L($"    [ScriptMethod(name: \"头标 [{id:X4}] 待补\", eventType: EventTypeEnum.TargetIcon, eventCondition: [\"Id:{id:X4}\"])]");
                L($"    public void Marker_{id}(Event ev, ScriptAccessory accessory)"); L("    {");
                L("        // TODO：根据点名对象、状态和攻略确定分摊/分散/指路；不自动猜半径和持续时间。"); L("    }");
            }
            foreach (var id in session.TetherIds)
            {
                L(); L($"    // 连线数字ID：{id}（0x{id:X4}）；文字名称：待填写对应机制名称。");
                foreach (var kind in new[] { "Tether", "TetherRemove" })
                {
                    L($"    [ScriptMethod(name: \"连线 [{id:X4}] {kind} 待补\", eventType: EventTypeEnum.{kind}, eventCondition: [\"Id:{id:X4}\"])]");
                    L($"    public void {kind}_{id}(Event ev, ScriptAccessory accessory)"); L("    {");
                    L("        // TODO：用本次事件 SourceId/TargetId 关联连线双方，再补机制规则和绘制清理。"); L("    }");
                }
            }
        }
        L(); L("    // 本片段出现的实体类型（DataId，不是角色实例ID）：");
        foreach (var n in session.NpcTypes) L($"    // DataId {n.DataId}（0x{n.DataId:X}）：{Comment(n.Name)}；{Comment(n.Kind)}");
        AppendRuntimeMethods(b,session,options);
        AppendPreviewMethods(b);
        AppendRotationMethods(b);
        AppendFacingMethods(b);
        AppendGroundFireMethods(b);
        AppendPhaseMethods(b);
        L();
        L("    private string BeginDrawLocked(ulong source, uint action, ScriptAccessory accessory)");
        L("    {"); L("        var key = (source, action);");
        L("        foreach (var old in new List<(ulong Source, uint Action)>(_active.Keys)) if (old.Source == source) ClearSkillLocked(old.Source, old.Action, accessory); // 新读条替代同来源旧读条。");
        L("        if (_active.TryGetValue(key, out var previous)) accessory.Method.RemoveDraw(\"^\" + previous + \"$\");");
        L("        var name = Prefix + action + \"_\" + source.ToString(\"X\") + \"_\" + (++_serial);");
        L("        _active[key] = name;"); L("        return name;"); L("    }"); L();
        L("    private void FinishDraw(Event ev, uint action, ScriptAccessory accessory)"); L("    {");
        L("        lock (_gate)"); L("        {");
        L("            var source = ev.SourceId;");
        L("            if (_pending.TryGetValue((source, action), out var pending) && pending.End > DraftNowMs() + 50) return; // 旧结算不能清掉新读条。");
        L("            var sequence = ev[\"Sequence\"];");
        L("            if (sequence.Length > 0)"); L("            {");
        L("                if (!_finished.Add((source, action, sequence))) return;");
        L("                if (_finished.Count > 4096) { _finished.Clear(); _finished.Add((source, action, sequence)); }");
        L("            }");
        L("            if (_active.TryGetValue((source, action), out var name))"); L("            {");
        L("                _active.Remove((source, action)); _pending.Remove((source, action));"); L("                accessory.Method.RemoveDraw(\"^\" + name + \"$\");");
        L("            }"); L("        }"); L("    }"); L();
        L("    private static int ReadDurationMs(Event ev, int fallback)"); L("    {");
        L("        var milliseconds = ev[\"DurationMilliseconds\"]; var duration = ev[\"Duration\"];");
        L("        if (milliseconds.Length > 0) return int.TryParse(milliseconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) && ms > 0 && ms <= 600000 ? ms : 0;");
        L("        if (duration.Length > 0) return double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && double.IsFinite(seconds) && seconds > 0 && seconds <= 600 ? Math.Max(1, (int)Math.Round(seconds * 1000)) : 0;");
        L("        return fallback;"); L("    }"); L();
        L("    public void Dispose()"); L("    {"); L("        lock (_gate)"); L("        {");
        L("            _disposed = true;"); L("            _active.Clear();");
        L("            _finished.Clear();");
        L("            _pending.Clear(); _eobjDraws.Clear(); _endedEobjs.Clear();");
        L("            if (_frameHandle.Length > 0) _accessory?.Method.UnregistFrameworkUpdateAction(_frameHandle);");
        L("            _frameHandle = \"\";");
        L("            ResetPreviewStateLocked();");
        L("            ResetDraftPhaseLocked();");
        L("            _accessory?.Method.RemoveDraw(\"^\" + Prefix + \".*\");");
        L("        }"); L("    }"); L("}");
        return new(b.ToString(), ExportNames.Safe(title) + ".cs", plans, notes.ToArray());
    }

    public static DraftExportResult Export(DraftSession session, DraftOptions options, string recordDirectory)
    {
        using var retentionLease=RecordingRetention.Protect(recordDirectory);
        options=DraftRules.Load(options);
        var rotations=RotationPlans(session,options).Select(r=>r.Sequence).ToArray();
        var groundFires=GroundFirePlans(session,options).Select(r=>r.Sequence).ToArray();
        var groundFireIds=groundFires.SelectMany(r=>new[] {r.SeedAction.Id,r.FollowAction.Id}).ToHashSet();
        var sequenceIds=rotations.Select(r=>r.FollowActionId).Concat(groundFireIds).ToHashSet();
        var code = Generate(session, options);
        var folder = Path.Combine(Path.GetFullPath(recordDirectory), "KdyDrafts");
        Directory.CreateDirectory(folder);
        string path;
        using(var stream=ExportNames.CreateScript(folder,Path.GetFileNameWithoutExtension(code.FileName),out path))
        using(var text=new StreamWriter(stream,new UTF8Encoding(true)))text.Write(code.Source);
        var details = Path.ChangeExtension(path, ".json");
        File.WriteAllText(details, JsonSerializer.Serialize(new
        {
            sourceLabel = session.Label, options.SkillFilter, incompleteFragment = session.Partial || options.MarkAsIncomplete,
            code.Notes, skills = code.Plans.Select(p => new { numericSkillId = p.Evidence.Action.Id,
                textSkillId = Name(p.Evidence.Action), generatedDrawing = p.HasDrawing||sequenceIds.Contains(p.Evidence.Action.Id), directCastDrawing=p.HasDrawing, sequenceDrawing=sequenceIds.Contains(p.Evidence.Action.Id), p.DrawType, p.Anchor,
                p.Length, p.Width, p.Radius, p.InnerRadius, p.AngleDegrees, p.FallbackDurationMs, p.ExtraDurationMs, p.Missing,
                p.SnapshotPosition, p.FollowOwnerRotation, p.FacingMode, p.RotationOffsetDegrees, p.Offset, p.WaveGroup,
                p.MaximumEnvelope, p.WarningDelayMs, p.WarningDurationMs, p.ConcurrentRanges, p.SourceDataIds, p.RuleEvidence,
                clientCastType = p.Evidence.Action.CastType, clientEffectRange = p.Evidence.Action.EffectRangeRaw,
                clientXAxisModifier = p.Evidence.Action.XAxisModifierRaw,
                angleBasis = p.Evidence.Action.Shape.AngleBasis, angleConflict = p.Evidence.Action.Shape.AngleConflict,
                omenId = p.Evidence.Action.OmenId, omenPath = p.Evidence.Action.OmenPath,
                omenAllyPath = p.Evidence.Action.OmenAllyPath, omenAltId = p.Evidence.Action.OmenAltId,
                omenAltPath = p.Evidence.Action.OmenAltPath, omenAltAllyPath = p.Evidence.Action.OmenAltAllyPath,
                p.ExcludedAsRaidwide, lifetime = groundFireIds.Contains(p.Evidence.Action.Id)?"起手读条显示已确认的整条步进路径；实际判定按来源和落点逐格销毁":sequenceIds.Contains(p.Evidence.Action.Id)?"前一轮结算后只显示下一轮；按机制时钟和实际结算清理":"读条结束", waves = p.Evidence.Windows, omenDelaysRaw = p.Evidence.OmenDelaysRaw,
                observedEndToEffectMs = p.Evidence.EffectExtraMs }),
            eobjs = session.EObjs, statuses = session.Statuses, environments = session.Environments,
            appearanceRanges=session.AppearanceRanges, environmentRanges=session.EnvironmentRanges, rotationSequences=rotations, castFacingRelations=FacingRelations(session,options), helpers=session.Helpers,
            groundFireSequences=groundFires,
            phases=session.Phases, hasWeatherContext=session.HasWeatherContext,
            options.RaidwideRadiusThreshold, options.RaidwideSkillFilter,
        }, JsonFormat.Pretty), new UTF8Encoding(false));
        var rulesPath = Path.Combine(folder, Path.GetFileNameWithoutExtension(code.FileName) + ".rules.json");
        if (!File.Exists(rulesPath)) File.WriteAllText(rulesPath, JsonSerializer.Serialize(code.Plans.Select(p => new DraftSkillRule
        {
            ActionId = p.Evidence.Action.Id, NameZh = Name(p.Evidence.Action), Enabled = false,
            Shape = p.DrawType == "Unknown" ? null : p.DrawType,
            Length = p.DrawType == "Rect" ? p.Length : null, Width = p.DrawType == "Rect" ? p.Width : null,
            Radius = p.DrawType is "Circle" or "Fan" or "Donut" ? p.Radius : null,
            InnerRadius = p.DrawType == "Donut" ? p.InnerRadius : null, AngleDegrees = p.DrawType == "Fan" ? p.AngleDegrees : null,
            Anchor = p.Anchor == "Unknown" ? null : p.Anchor, Evidence = "",
            FacingMode = p.FacingMode, RotationOffsetDegrees = p.RotationOffsetDegrees, Offset = p.Offset,
            SnapshotPosition = p.SnapshotPosition, WaveGroup = p.WaveGroup,
            MaximumEnvelope = p.MaximumEnvelope, WarningDelayMs = p.WarningDelayMs,
            WarningDurationMs = p.WarningDurationMs, ConcurrentRanges = p.ConcurrentRanges,
            SourceDataIds = p.SourceDataIds,
        }), JsonFormat.Pretty), new UTF8Encoding(false));
        return new(path, details, code.Plans.Length, code.Plans.Where(p=>p.HasDrawing).Select(p=>p.Evidence.Action.Id).Concat(sequenceIds).Distinct().Count());
    }

    public static DraftPlan Plan(DraftSkill skill) => Plan(skill,new DraftOptions());

    public static DraftPlan Plan(DraftSkill skill, DraftOptions options)
    {
        var original = skill.Action;
        skill = skill with
        {
            Action = OmenGeometry.Complete(original),
            Shapes = skill.Shapes.Select(s => OmenGeometry.Complete(original, s)).ToArray(),
        };
        var rule = options.SkillRules.FirstOrDefault(r => r.Enabled && r.ActionId == skill.Action.Id);
        if (rule != null)
            skill = skill with
            {
                Action = skill.Action with { Shape = DraftRules.Apply(rule, skill.Action.Shape) },
                Shapes = skill.Shapes.Select(s => DraftRules.Apply(rule, s)).ToArray(),
            };
        var missing = new List<string>();
        if (skill.Casts == 0) missing.Add("未记录到该ID读条；需要查明前置信号、实际触发时机和持续时间。");
        var anchor = rule?.Anchor ?? (skill.Anchors.Length == 1 && skill.Anchors[0] != "Unknown" ? skill.Anchors[0] : "Unknown");
        var anchorEvidence="";
        if(rule?.Anchor==null && skill.Casts>0 && skill.ExplicitPlayerTargetCasts==skill.Casts && skill.Action.CastType is 2 or 7)
        {
            anchor="Target";
            anchorEvidence="每次读条包均明确指定非自身玩家目标，按目标中心生成候选；不以滞后的对象位置把目标误判成固定地面。目标跟随/快照仍须按实际机制核对。";
        }
        else if(rule?.Anchor==null && anchor=="Unknown" && skill.Casts>0 && skill.CastPositionSamples==skill.Casts &&
            skill.Anchors.All(a=>a is "Source" or "EffectPosition"))
        {
            anchor="EffectPosition";
            anchorEvidence="全部读条均有明确包内位置；Source/EffectPosition混合样本按每次事件位置绘制，不因缓存位置滞后整项跳过。";
        }
        var facingMode = rule?.FacingMode ?? (rule?.FollowOwnerRotation == true ? "Owner" : "Cast");
        if (anchor == "Unknown") missing.Add("范围锚点未知或本场样本不一致，需要确认来源中心/目标中心/地面落点。");
        var shapes = skill.Shapes.Length > 0 ? skill.Shapes : [skill.Action.Shape];
        float? One(Func<ShapeInfo, float?> read)
        {
            var values = shapes.Select(read).Where(x => x.HasValue && float.IsFinite(x.Value) && x.Value >= 0)
                .Select(x => MathF.Round(x!.Value, 3)).Distinct().ToArray();
            return values.Length == 1 ? values[0] : null;
        }
        var length = One(s => s.Length); var width = One(s => s.Width); var radius = One(s => s.Radius);
        var inner = One(s => s.InnerRadius); var angle = One(s => s.AngleDegrees);
        var type = rule?.Shape ?? (skill.Action.CastType switch { 2 or 5 or 7 => "Circle", 4 or 12 => "Rect", 3 or 13 => "Fan", 10 => "Donut", _ => "Unknown" });
        if (type == "Unknown") missing.Add("形状尚不能解释为基础圆形/矩形/扇形/月环，需补真实机制。");
        if ((type is "Circle" or "Donut") && radius is not > 0) missing.Add("半径缺失或候选不唯一。");
        if (type == "Rect" && (length is not > 0 || width is not > 0)) missing.Add("矩形长度/全宽缺失或候选不唯一。");
        if (type == "Fan")
        {
            radius ??= length;
            if (shapes.Any(s => s.AngleConflict)) { angle = null; missing.Add("扇形角度证据冲突，需核对Omen及原记录。"); }
            if (radius is not > 0) missing.Add("扇形半径缺失或候选不唯一。");
            if (angle is not (> 0 and <= 360)) missing.Add("扇形全角度缺失或候选不唯一；" + skill.Action.Shape.AngleBasis);
        }
        if (type == "Donut" && (!inner.HasValue || inner < 0 || inner >= radius)) missing.Add("月环内半径缺失或不合法，不能由外半径推算。");
        if (anchor == "Target" && (type is "Rect" or "Fan") && rule == null) missing.Add("目标中心的定向范围还需确认面向依据，可在范围修订中明确。");
        if (facingMode == "Owner" && (anchor == "EffectPosition" || rule?.SnapshotPosition == true)) missing.Add("固定位置没有Owner，不能跟随Owner朝向。");
        if (facingMode is "Target" or "TargetSnapshot" && anchor == "Target") missing.Add("锚点与方向目标相同，无法确定方向。");
        var durations = skill.CastSeconds.Where(x => float.IsFinite(x) && x > 0 && x <= 600).Order().ToArray();
        // Variable casts cannot safely borrow the median of a different occurrence.
        var fallback = durations.Length == 1 ? (int)Math.Round(durations[0] * 1000) : 0;
        // A runtime cast event still supplies its own duration; never invent a 3s/5s default.
        var raidwide = IsRaidwide(skill.Action,shapes,options,type);
        if (raidwide) missing.Add("单次全场AOE，按设置不绘制。");
        return new(skill, type, anchor, length, width, radius, inner, angle, fallback, 0, missing.ToArray())
        { ExcludedAsRaidwide = raidwide, SnapshotPosition = rule?.SnapshotPosition ?? false,
            FollowOwnerRotation = facingMode == "Owner", FacingMode = facingMode,
            RotationOffsetDegrees = rule?.RotationOffsetDegrees ?? 0, Offset = rule?.Offset, WaveGroup = rule?.WaveGroup,
            MaximumEnvelope = rule?.MaximumEnvelope ?? false, WarningDelayMs = rule?.WarningDelayMs ?? 0,
            WarningDurationMs = rule?.WarningDurationMs, ConcurrentRanges = rule?.ConcurrentRanges ?? false,
            SourceDataIds = rule?.SourceDataIds is { Length: >0 } restriction ? restriction : skill.SourceDataIds.Where(x=>x>0).Distinct().Order().ToArray(),
            AnchorEvidence=anchorEvidence,
            RuleEvidence = rule?.Evidence ?? "" };
    }

    private static bool IsRaidwide(ActionInfo action, ShapeInfo[] shapes,DraftOptions options,string? drawType = null)
    {
        if (!string.IsNullOrWhiteSpace(options.RaidwideSkillFilter) && KdyDraftCapture.Matches(action,options.RaidwideSkillFilter)) return true;
        if ((drawType != null ? drawType != "Circle" : action.CastType is not (2 or 5 or 7)) || !float.IsFinite(options.RaidwideRadiusThreshold) || options.RaidwideRadiusThreshold <= 0) return false;
        var radii=shapes.Select(s=>s.Radius).Where(r=>r.HasValue && float.IsFinite(r.Value)).Select(r=>r!.Value).ToArray();
        return radii.Length>0 && radii.Min()>=options.RaidwideRadiusThreshold;
    }

    private static string Name(ActionInfo action) => string.IsNullOrWhiteSpace(action.NameZh) ? "（中文名缺失，待补）" : action.NameZh;
    private static string AnchorName(string anchor) => anchor switch { "Source" => "来源实体", "Target" => "读条目标实体", "EffectPosition" => "事件地面位置", _ => "未知" };
    private static string Literal(string value) => JsonSerializer.Serialize(value);
    private static string Comment(string value) => new(value.Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c).ToArray());
    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Float(float value) => value.ToString("R", CultureInfo.InvariantCulture) + "f";
}
