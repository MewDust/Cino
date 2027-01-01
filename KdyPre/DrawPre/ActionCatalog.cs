using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using ActionRow = Lumina.Excel.Sheets.Action;

namespace DrawPre;

internal sealed class ActionCatalog : IActionCatalog
{
    private readonly ExcelSheet<ActionRow> actions;
    private readonly ExcelSheet<Status> statuses;
    private readonly ExcelSheet<BNpcName> npcNames;
    private readonly Dictionary<(byte, uint), ActionInfo> cache = [];
    private readonly Dictionary<uint,string> duties=[],territoryNames=[];
    public string Language { get; }

    public ActionCatalog(IDataManager data)
    {
        // Request Chinese explicitly. CN Dalamud also supplies Chinese as its default language.
        // Missing Chinese sheets must be visible rather than mislabelled as Chinese.
        try
        {
            actions = data.GetExcelSheet<ActionRow>(ClientLanguage.ChineseSimplified);
            Language = "ChineseSimplified";
        }
        catch
        {
            actions = data.GetExcelSheet<ActionRow>();
            Language = data.Language.ToString();
        }
        statuses = data.GetExcelSheet<Status>();
        npcNames = data.GetExcelSheet<BNpcName>();
        ExcelSheet<ContentFinderCondition> dutyRows;
        ExcelSheet<TerritoryType> territoryRows;
        try{dutyRows=data.GetExcelSheet<ContentFinderCondition>(ClientLanguage.ChineseSimplified);territoryRows=data.GetExcelSheet<TerritoryType>(ClientLanguage.ChineseSimplified);}
        catch{dutyRows=data.GetExcelSheet<ContentFinderCondition>();territoryRows=data.GetExcelSheet<TerritoryType>();}
        foreach(var row in dutyRows)if(!string.IsNullOrWhiteSpace(row.Name.ToString()))duties[row.RowId]=row.Name.ToString();
        foreach(var row in territoryRows)
        {
            var name=duties.GetValueOrDefault(row.ContentFinderCondition.RowId)??row.PlaceName.ValueNullable?.Name.ToString();
            if(!string.IsNullOrWhiteSpace(name))territoryNames[row.RowId]=name;
        }
    }

    public string DutyName(uint contentFinderId,uint territoryId)=>duties.GetValueOrDefault(contentFinderId)??territoryNames.GetValueOrDefault(territoryId)??"未识别副本";

    public ActionInfo Get(byte type, uint id, float? hitbox = null)
    {
        if (!cache.TryGetValue((type, id), out var info))
        {
            var row = type == 1 ? actions.GetRowOrDefault(id) : null;
            if (row is { } a)
                info = new()
                {
                    Id = id, ActionType = type, NameZh = a.Name.ToString(), NameLanguage = Language, Found = true,
                    IsPlayerAction = a.IsPlayerAction, ActionCategoryId = a.ActionCategory.RowId,
                    IsAutoAttack = IsAutoAttack(a.ActionCategory.RowId, a.Name.ToString()),
                    CastType = a.CastType, EffectRangeRaw = a.EffectRange, XAxisModifierRaw = a.XAxisModifier,
                    TargetSelectionRangeRaw = a.Range, SheetCastSeconds = a.Cast100ms / 10f,
                    OmenId = a.Omen.RowId, OmenPath = a.Omen.ValueNullable?.Path.ToString(),
                    OmenAllyPath = a.Omen.ValueNullable?.PathAlly.ToString(),
                    OmenAltId = a.OmenAlt.RowId, OmenAltPath = a.OmenAlt.ValueNullable?.Path.ToString(),
                    OmenAltAllyPath = a.OmenAlt.ValueNullable?.PathAlly.ToString(),
                    Shape = Geometry.Interpret(a.CastType, a.EffectRange, a.XAxisModifier),
                };
            else
                info = new() { Id = id, ActionType = type, NameZh = type == 1 ? "未找到技能" : $"非技能类型 {type}",
                    NameLanguage = Language, Shape = Geometry.Unknown };
            info = OmenGeometry.Complete(info);
            cache[(type, id)] = info;
        }
        return info.CastType.HasValue ? info with
        {
            Shape = Geometry.Interpret(info.CastType.Value, info.EffectRangeRaw!.Value, info.XAxisModifierRaw!.Value, hitbox) with
            {
                AngleDegrees = info.Shape.AngleDegrees, AngleBasis = info.Shape.AngleBasis,
                AngleConflict = info.Shape.AngleConflict, Note = info.Shape.Note,
            },
        } : info;
    }

    public string StatusName(uint id) => statuses.GetRowOrDefault(id)?.Name.ToString() ?? "";
    public string NpcName(uint id) => npcNames.GetRowOrDefault(id)?.Singular.ToString() ?? "";

    internal static bool IsAutoAttack(uint category, string name) => category == 1 || name.Trim() is
        "攻击" or "射击" or "自动攻击" or "自动射击" ||
        string.Equals(name.Trim(), "Attack", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name.Trim(), "Auto-attack", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name.Trim(), "Shot", StringComparison.OrdinalIgnoreCase);
}
