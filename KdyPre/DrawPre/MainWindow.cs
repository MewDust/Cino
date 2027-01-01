using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace DrawPre;

internal sealed class MainWindow(Recorder recorder, NativeCapture native, Configuration config,
    Func<string> status, Func<ClockStamp?> stamp, Action<string> start, Action stop,
    Action<string> mark, Action folder, Action saveConfig, Action<DraftOptions, string> generateDraft,
    Func<string> draftStatus, Action draftFolder, Action clear) : IPluginUi
{
    private bool open = true;
    private string label = "ARR";
    private string note = "";
    private string search = "";
    private string selected = "";
    private bool onlyMarkers;
    private string draftName = "", draftAuthor = "MewDust", draftFilter = "", draftSource = "";
    private bool draftMechanics = true, draftFragment = true;
    private int draftTerritory;
    private float draftRaidwideRadius = 40;
    private string draftRaidwideIds = "";
    private string draftRules = "";
    private bool draftSequential = true;
    private string recoveryReason = "";
    public void ShowRecovery(string reason) => recoveryReason = reason;
    public void Open() => open = true;
    public void Dispose() { }

    public void Draw()
    {
        if (!open) return;
        ImGui.SetNextWindowSize(new Vector2(1050, 700), ImGuiCond.FirstUseEver);
        if (!ImGui.Begin("DrawPre — ARR 绘制数据记录###DrawPre", ref open)) { ImGui.End(); return; }
        try
        {
            if (recoveryReason.Length > 0)
            {
                ImGui.TextWrapped("网页界面暂不可用，已启用恢复界面：" + recoveryReason);
                ImGui.Separator();
            }
            ImGui.TextUnformatted(status());
            var now = stamp();
            ImGui.TextUnformatted(now?.InReplay == true
                ? $"ARR {Time(now.ReplayMs)}   倍速 {now.Speed:0.##}   {(now.Paused ? "暂停" : "播放")}"
                : "当前未处于 ARR 回放；可先开始记录，再播放目标录像");
            ImGui.TextUnformatted($"事件 {recorder.EventCount:N0}    技能 {recorder.Skills.Count}    实体记录 {recorder.EntityCount}    场上 {recorder.LiveEntityCount}");
            if (recorder.IsRecording && recorder.Dropped > 0)
                ImGui.TextColored(new Vector4(1, .3f, .2f, 1), $"已检测到队列丢失 {recorder.Dropped} 条，本次记录不完整");
            ImGui.SetNextItemWidth(260);
            ImGui.InputText("本场标题", ref label, 160);
            if (!recorder.IsRecording)
            {
                if (ImGui.Button("开始记录")) start(label);
            }
            else if (ImGui.Button("停止并保存")) stop();
            ImGui.SameLine();
            if (ImGui.Button("清空当前记录")) {clear();selected="";}
            if(ImGui.IsItemHovered())ImGui.SetTooltip("停止采集并清空本场缓存；已写入文件保留。");
            ImGui.SameLine();
            if (ImGui.Button("打开导出目录")) folder();
            ImGui.SameLine();
            ImGui.SetNextItemWidth(250);
            ImGui.InputText("标记备注", ref note, 300);
            ImGui.SameLine();
            if (ImGui.Button("添加标记") && recorder.IsRecording) mark(note);
            ImGui.Separator();
            if (ImGui.BeginTabBar("DrawPreTabs"))
            {
                if (ImGui.BeginTabItem("技能")) { Skills(); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("实体/点名/连线")) { Events(true); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("时间线")) { Events(false); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("KDY草稿")) { Draft(); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("EObj范围")) { EObjs(); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("Helper作用")) { Helpers(); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("设置")) { Settings(); ImGui.EndTabItem(); }
                if (ImGui.BeginTabItem("接口"))
                {
                    foreach (var (name, state) in native.Capabilities) ImGui.TextUnformatted($"{name}: {state}");
                    ImGui.TextUnformatted($"原生采集异常累计：{native.Failures}；本场处理异常：{recorder.ProcessingFailures}");
                    ImGui.TextWrapped("生成包接口不可用时仍有对象表采样。核心事件接口缺失时不能开始记录。更新游戏后应重新核对接口。\n实体移动、状态和已有连线是采样值。原始事件及完整数据写入文件；界面只展示最近600条事件。");
                    ImGui.EndTabItem();
                }
                ImGui.EndTabBar();
            }
            if (selected.Length > 0)
            {
                if (ImGui.Button("复制选中项 JSON")) ImGui.SetClipboardText(selected);
                ImGui.SameLine();
                if (ImGui.Button("关闭详情")) selected = "";
                ImGui.BeginChild("detail", new Vector2(0, 160), true);
                ImGui.TextUnformatted(selected);
                ImGui.EndChild();
            }
        }
        finally { ImGui.End(); }
    }

    private void Skills()
    {
        ImGui.TextWrapped("长宽/半径是客户端表候选，未知项显示“—”。扇形角度为全角度，标准Omen命名可自动解析；详情保留路径依据。数据不等于已验证的服务器边界。");
        ImGui.InputText("搜索 ID / 中文名", ref search, 160);
        if (!ImGui.BeginTable("skills", 10, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable,
            new Vector2(0, selected.Length > 0 ? 250 : 390))) return;
        foreach (var column in new[] { "ID / 类型", "中文名", "形状", "长", "宽", "半径", "全角度°", "读条/效果", "原值 范围/宽", "详情" }) ImGui.TableSetupColumn(column);
        ImGui.TableSetupScrollFreeze(0, 1); ImGui.TableHeadersRow();
        foreach (var s in recorder.Skills.OrderBy(s => s.Action.ActionType).ThenBy(s => s.Action.Id))
        {
            var a = s.Action;
            if (!Match($"{a.Id} {a.Id:X} {a.NameZh}")) continue;
            ImGui.TableNextRow();
            Cell($"{a.Id} / {a.ActionType}"); Cell(a.NameZh); Cell(a.Shape.Shape);
            Cell(Candidates(s.LengthCandidates, a.Shape.Length)); Cell(Candidates(s.WidthCandidates, a.Shape.Width)); Cell(Candidates(s.RadiusCandidates, a.Shape.Radius));
            Cell(a.Shape.AngleConflict ? "冲突" : a.Shape.AngleDegrees?.ToString("0.###") ?? "—");
            Cell($"{s.Casts} / {s.EffectPackets}"); Cell($"{a.EffectRangeRaw} / {a.XAxisModifierRaw}");
            ImGui.TableNextColumn();
            if (ImGui.SmallButton($"查看##{a.ActionType}_{a.Id}")) selected = JsonSerializer.Serialize(s, JsonFormat.Pretty);
        }
        ImGui.EndTable();
    }

    private void Events(bool mechanisms)
    {
        ImGui.InputText("搜索类型 / ID / 名称", ref search, 160);
        if (mechanisms) ImGui.Checkbox("只看点名和连线", ref onlyMarkers);
        if (!ImGui.BeginTable("events", 6, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable,
            new Vector2(0, selected.Length > 0 ? 250 : 390))) return;
        foreach (var column in new[] { "录像时间 / 段", "类型", "技能/图标/连线 ID", "来源/实体", "目标", "详情" }) ImGui.TableSetupColumn(column);
        ImGui.TableSetupScrollFreeze(0, 1); ImGui.TableHeadersRow();
        foreach (var e in recorder.Recent)
        {
            var marker = e.Type == "TargetIcon" || e.Type.StartsWith("Tether", StringComparison.Ordinal);
            if (mechanisms && (onlyMarkers ? !marker : !marker && e.Entity == null && !e.Type.StartsWith("Status", StringComparison.Ordinal) && e.Type != "EnvControl")) continue;
            var source = e.Entity?.Name ?? e.Source?.Name ?? e.SourceId ?? "";
            var target = e.Target?.Name ?? e.TargetId ?? "";
            uint? id = e.Action?.Id ?? e.Id ?? e.Environment?.Index;
            if (e.Environment is {} env) { source=$"EventId {env.EventId:X8}"; target=$"State {env.State:X4} / Timeline {env.TimelineIndex:X4}"; }
            if (!Match($"{e.Type} {id} {id:X} {source} {target} {e.Action?.NameZh} {e.Entity?.DataId} {e.Note}")) continue;
            ImGui.TableNextRow();
            Cell($"{Time(e.ReplayMs)} / {e.Segment}"); Cell(e.Type);
            Cell(id.HasValue ? $"{id} / {id:X4}" : ""); Cell(source); Cell(target);
            ImGui.TableNextColumn();
            if (ImGui.SmallButton($"查看##event{e.Sequence}")) selected = JsonSerializer.Serialize(e, JsonFormat.Pretty);
        }
        ImGui.EndTable();
    }

    private void Settings()
    {
        var auto = config.AutoStartReplay;
        if (ImGui.Checkbox("检测到 ARR 播放时自动开始（整段回放）", ref auto)) { config.AutoStartReplay = auto; saveConfig(); }
        var positions = config.RecordPositions;
        if (ImGui.Checkbox("记录实体位置变化", ref positions)) { config.RecordPositions = positions; saveConfig(); }
        var statuses = config.RecordStatuses;
        if (ImGui.Checkbox("记录状态增加/刷新/移除", ref statuses)) { config.RecordStatuses = statuses; saveConfig(); }
        var interval = config.PositionIntervalMs;
        if (ImGui.SliderInt("位置采样间隔（毫秒）", ref interval, 100, 1000)) { config.PositionIntervalMs = interval; saveConfig(); }
        var path = config.ExportDirectory;
        ImGui.SetNextItemWidth(650);
        if (ImGui.InputText("导出根目录（留空使用插件配置目录）", ref path, 2048)) config.ExportDirectory = path;
        if (ImGui.Button("保存目录设置")) saveConfig();
        ImGui.TextWrapped("建议在目标战斗开始前点击开始，结束后停止。暂停不会停止记录；回跳产生新分段。\n可用命令：/drawpre start 标题、/drawpre stop、/drawpre mark 备注、/drawpre folder。\n玩家侧只保留点名、连线和状态Buff，顶层引用使用本场匿名编号；玩家技能及独立实体/位置事件不记录。\n怪物技能的完整目标列表、附带实体快照及原始参数保留玩家引用，可包含玩家ID、名称和位置。");
    }

    private void Draft()
    {
        ImGui.TextWrapped("根据本场已记录片段生成可继续编辑的 .cs 草稿。每个技能注明数字ID和中文名；未知范围、锚点及仅有结算的技能保留 TODO。");
        ImGui.TextUnformatted($"当前记录可用技能：{recorder.DraftSkillCount}；EObj类型：{recorder.DraftEObjCount}；状态/环境变体：{recorder.DraftMechanicCount}");
        ImGui.SetNextItemWidth(620);
        ImGui.InputText("已有记录目录 / events.jsonl（留空用当前记录）", ref draftSource, 2048);
        if (recorder.LastDirectory.Length > 0 && ImGui.SmallButton("使用最近记录目录")) draftSource = recorder.LastDirectory;
        ImGui.SetNextItemWidth(430); ImGui.InputText("脚本显示名（留空自动命名）", ref draftName, 256);
        ImGui.SetNextItemWidth(260); ImGui.InputText("作者", ref draftAuthor, 128);
        ImGui.SetNextItemWidth(620); ImGui.InputText("中文名 / 数字ID 筛选（逗号分隔，留空全部）", ref draftFilter, 2048);
        ImGui.TextDisabled("示例：沉重冲击,25556,0x63D6；同名的不同数字ID分别保留。");
        ImGui.SetNextItemWidth(160);
        if (ImGui.InputInt("覆盖区域ID（0=读取记录）", ref draftTerritory)) draftTerritory = Math.Max(0, draftTerritory);
        ImGui.Checkbox("同时生成头标、连线、Buff及环境控制的待补入口", ref draftMechanics);
        ImGui.SetNextItemWidth(620);
        ImGui.InputText("范围修订 JSON（可选，按数字技能ID）", ref draftRules,2048);
        ImGui.TextDisabled("生成时附带.rules.json模板。填写月环内径/角度/锚点及依据、设enabled=true后，可在此选入重新生成。");
        ImGui.Checkbox("标记为不完整片段", ref draftFragment);
        ImGui.Checkbox("按波次依次显示，同一波一起显示", ref draftSequential);
        ImGui.TextDisabled("明确关联的实体出现、盘面显现或交换helper可提前绘制；短读条接管。未见过的状态/连线组合保留待补。");
        ImGui.SetNextItemWidth(160);
        if (ImGui.InputFloat("单次全场实心圆半径阈值（米，0关闭）", ref draftRaidwideRadius)) draftRaidwideRadius = Math.Max(0,draftRaidwideRadius);
        ImGui.SetNextItemWidth(620);
        ImGui.InputText("另行跳过的全场技能（中文名/ID，逗号分隔）", ref draftRaidwideIds,2048);
        ImGui.TextDisabled("全场阈值仅用于单个实心圆；不会因多波合起来覆盖全场而过滤，也不按外半径过滤月环/扇形/矩形。");
        if (ImGui.Button("生成 KDY 绘制草稿"))
            generateDraft(new() { ScriptName = draftName, Author = draftAuthor, SkillFilter = draftFilter,
                TerritoryOverride = (uint)draftTerritory, IncludeMechanicStubs = draftMechanics,
                MarkAsIncomplete = draftFragment, SequentialRanges = draftSequential,
                RaidwideRadiusThreshold = draftRaidwideRadius, RaidwideSkillFilter = draftRaidwideIds, GeometryRulesPath = draftRules }, draftSource);
        ImGui.SameLine();
        if (ImGui.Button("打开生成目录")) draftFolder();
        ImGui.TextWrapped(draftStatus());
        ImGui.TextWrapped("输出到对应记录目录的 KdyDrafts：.cs 脚本、.json 待补清单和.rules.json范围修订模板。可在记录中途生成；Buff/环境入口保留原始参数及采样限制。");
    }

    private void EObjs()
    {
        ImGui.TextWrapped("EObj单独记录状态、动画、出现/结束以及关联技能范围。物件判定圈不是AOE半径；空间邻近仅作为候选。");
        if (!ImGui.BeginTable("eobjs",5,ImGuiTableFlags.Borders|ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY|ImGuiTableFlags.Resizable,new Vector2(0,360))) return;
        foreach(var name in new[]{"DataId / 名称","状态","LayoutId","关联数字技能ID / 中文名","详情"}) ImGui.TableSetupColumn(name);
        ImGui.TableHeadersRow();
        foreach(var eo in recorder.EObjSnapshot())
        {
            ImGui.TableNextRow(); Cell($"{eo.Object.DataId} / {eo.Object.Name}"); Cell(string.Join(",",eo.States));
            Cell(eo.Object.LayoutId?.ToString()??"");
            Cell(string.Join("; ",eo.Ranges.Select(r=>$"{r.Action.Id} {r.Action.NameZh} [{r.Association}]")));
            ImGui.TableNextColumn(); if(ImGui.SmallButton($"查看##eo{eo.Object.DataId}")) selected=JsonSerializer.Serialize(eo,JsonFormat.Pretty);
        }
        ImGui.EndTable();
    }

    private bool Match(string text) => search.Length == 0 || text.Contains(search, StringComparison.OrdinalIgnoreCase);
    private void Helpers()
    {
        ImGui.TextWrapped("按本场事件关联helper的作用、技能、连线及对应范围；未知作用保留待关联。预先加载不等于机制已经激活，空间邻近不等于因果。完整依据保存于helpers.csv和session.json。");
        if(!ImGui.BeginTable("helpers",5,ImGuiTableFlags.Borders|ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY|ImGuiTableFlags.Resizable,new Vector2(0,360))) return;
        foreach(var title in new[]{"DataId / 名称","作用 / 候选","技能ID","连线 / 对应范围","依据"}) ImGui.TableSetupColumn(title);
        ImGui.TableHeadersRow();
        foreach(var helper in recorder.HelperSnapshot())
        {
            ImGui.TableNextRow(); Cell($"{helper.DataId} / {helper.Name}"); Cell(string.Join(";",helper.Roles));
            Cell(string.Join(",",helper.ActionIds)); Cell($"{string.Join(",",helper.TetherIds)} → {string.Join(",",helper.RelatedRangeIds)}");
            ImGui.TableNextColumn(); if(ImGui.SmallButton($"查看##helper{helper.DataId}")) selected=JsonSerializer.Serialize(helper,JsonFormat.Pretty);
        }
        ImGui.EndTable();
    }
    private static void Cell(string value) { ImGui.TableNextColumn(); ImGui.TextUnformatted(value); }
    private static string Number(float? n) => n?.ToString("0.###", CultureInfo.InvariantCulture) ?? "—";
    private static string Candidates(HashSet<float> values, float? fallback)
    {
        var s = SessionWriter.Candidates(values, fallback);
        return s.Length == 0 ? "—" : s;
    }
    private static string Time(double? ms) => ms.HasValue ? $"{(int)(ms / 60000):00}:{(ms / 1000 % 60):00.000}" : "—";
}
