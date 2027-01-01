using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static int[] SkillPhases(DraftSession session, uint action) => session.Phases.Where(p => p.ActionIds.Contains(action)).Select(p => p.Number).Distinct().Order().ToArray();
    private static string PhaseGroup(DraftSession session, uint action)
    {
        var phases = SkillPhases(session, action);
        return phases.Length == 0 ? (session.Phases.Length == 0 ? "技能绘制（未分P）" : "阶段归属待确认") : string.Join(" / ", phases.Select(n => "P" + n)) + (phases.Length > 1 ? " 共用技能" : " 技能");
    }
    private static void AppendPhaseFields(StringBuilder b, DraftSession session)
    {
        b.AppendLine("    #region 天气分P与阶段清理");
        b.AppendLine("    // 仅当记录内实际发生同地图天气变化才分P；无变化时不分P。换地图、重复天气和回放跳转不增加P。");
        if (session.Phases.Length == 0) b.AppendLine(session.HasWeatherContext ? "    // 从开始到结束未记录到同地图天气变化：本脚本不分P，不启用阶段计数或门控。" : "    // 当前记录缺少地图/天气上下文，旧技能归属待确认：本脚本不分P，不按名称/时间猜阶段。重新记录可补全天气证据。");
        foreach (var phase in session.Phases)
        {
            b.AppendLine($"    // P{phase.Number}：" + string.Join("；", phase.Contexts.Select(c => $"区域{c.TerritoryId}/地图{c.MapId}/天气{c.WeatherId}")));
            foreach (var edge in phase.EnteringTransitions) b.AppendLine($"    // 进入P{phase.Number}：地图{edge.MapId}不变，天气{edge.FromWeatherId} → {edge.ToWeatherId}。");
        }
        b.AppendLine($"    private static readonly bool HasRecordedPhases = {(session.Phases.Length > 1 ? "true" : "false")};");
        b.AppendLine("    private int _draftPhase; public int CurrentDraftPhase => _draftPhase; // 0表示不分P。");
        b.AppendLine("    private bool _phaseReady; private uint _phaseTerritory, _phaseMap; private byte _phaseWeather;");
        b.AppendLine("    private readonly (int Phase, uint Territory, uint Map, byte Weather)[] _phaseContexts = new (int,uint,uint,byte)[] {");
        foreach (var p in session.Phases) foreach (var c in p.Contexts) b.AppendLine($"        ({p.Number}, {c.TerritoryId}u, {c.MapId}u, {c.WeatherId}),");
        b.AppendLine("    };");
        b.AppendLine("    private readonly Dictionary<uint,int[]> _skillPhases = new() {");
        foreach (var s in session.Skills)
        {
            var phases = SkillPhases(session, s.Action.Id);
            if (phases.Length > 0) b.AppendLine($"        [{s.Action.Id}u] = new int[] {{ {string.Join(", ", phases)} }}, // {Comment(Name(s.Action))}");
        }
        b.AppendLine("    };");
        b.AppendLine("    #endregion");
    }
    private static void AppendPhaseMethods(StringBuilder b) => b.AppendLine("""

    private void ResetDraftPhaseLocked() { _draftPhase = HasRecordedPhases ? 1 : 0; _phaseReady = false; _phaseTerritory = _phaseMap = 0; _phaseWeather = 0; }
    private bool DraftSkillAllowed(uint action)
    {
        if (!_phaseReady || !_skillPhases.TryGetValue(action, out var phases)) return true;
        foreach (var phase in phases) if (phase == _draftPhase) return true;
        return false;
    }
    private unsafe void UpdateDraftPhaseLocked()
    {
        if (!HasRecordedPhases) return;
        var main = FFXIVClientStructs.FFXIV.Client.Game.GameMain.StaticAddressPointers.pInstance;
        var manager = FFXIVClientStructs.FFXIV.Client.Game.WeatherManager.StaticAddressPointers.pInstance;
        if (main == null || manager == null) return;
        var weather = FFXIVClientStructs.FFXIV.Client.Game.WeatherManager.MemberFunctionPointers.GetCurrentWeather != null ? manager->GetCurrentWeather() : manager->WeatherId;
        ApplyDraftWeatherLocked(main->CurrentTerritoryTypeId, main->CurrentMapId, weather);
    }
    private void ApplyDraftWeatherLocked(uint territory, uint map, byte weather)
    {
        if (!HasRecordedPhases) return;
        if (territory == 0 || map == 0 || weather == 0) return;
        if (!_phaseReady)
        {
            _phaseReady = true; _phaseTerritory = territory; _phaseMap = map; _phaseWeather = weather;
            // A replay opened in the middle can align only to one unique
            // observed context; repeated weather never guesses a phase.
            var phase = 0;
            foreach (var c in _phaseContexts) if (c.Territory == territory && c.Map == map && c.Weather == weather)
            { if (phase == 0) phase = c.Phase; else if (phase != c.Phase) { phase = -1; break; } }
            if (phase > 0) _draftPhase = phase;
            return;
        }
        if (_phaseTerritory != territory || _phaseMap != map)
        { _phaseTerritory = territory; _phaseMap = map; _phaseWeather = weather; return; }
        if (_phaseWeather == weather) return;
        _phaseWeather = weather; _draftPhase++;
        _pending.Clear(); _active.Clear(); _finished.Clear(); _eobjDraws.Clear(); _endedEobjs.Clear();
        ResetPreviewStateLocked(); // 地火、旋转、朝向、环境、实体显现和连线缓存。
        _accessory?.Method.RemoveDraw("^" + Prefix + ".*");
    }
""");
}
