using System.Text.Json;

namespace DrawPre;

// Explicit author corrections; client-sheet fields on ActionInfo are preserved.
public sealed record DraftSkillRule
{
    public uint ActionId { get; init; }
    public string NameZh { get; init; } = "";
    public bool Enabled { get; init; }
    public string? Shape { get; init; }
    public float? Length { get; init; }
    public float? Width { get; init; }
    public float? Radius { get; init; }
    public float? InnerRadius { get; init; }
    public float? AngleDegrees { get; init; }
    public string? Anchor { get; init; }
    public bool SnapshotPosition { get; init; }
    public bool FollowOwnerRotation { get; init; }
    public string Evidence { get; init; } = "";
}

public static class DraftRules
{
    public static DraftOptions Load(DraftOptions options)
    {
        var rules = options.SkillRules;
        if (!string.IsNullOrWhiteSpace(options.GeometryRulesPath))
        {
            var path = Path.GetFullPath(options.GeometryRulesPath.Trim().Trim('"'));
            try
            {
                rules = JsonSerializer.Deserialize<DraftSkillRule[]>(File.ReadAllText(path),
                    new JsonSerializerOptions(JsonFormat.Compact) { PropertyNameCaseInsensitive = true })
                    ?? throw new InvalidDataException("范围修订JSON必须是数组。");
            }
            catch (JsonException ex) { throw new InvalidDataException("范围修订JSON格式错误：" + ex.Message, ex); }
        }
        if (rules.Any(r => r == null)) throw new InvalidDataException("范围修订数组不能包含null条目。");
        rules = rules.Where(r => r.Enabled).ToArray();
        if (rules.Select(r => r.ActionId).Distinct().Count() != rules.Length) throw new InvalidDataException("范围修订存在重复数字技能ID。");
        foreach (var rule in rules)
        {
            if (rule.ActionId == 0 || string.IsNullOrWhiteSpace(rule.Evidence)) throw new InvalidDataException("启用的范围修订需填写数字技能ID和evidence依据。");
            if (rule.Shape is not (null or "Circle" or "Rect" or "Fan" or "Donut")) throw new InvalidDataException($"技能{rule.ActionId}的shape应为Circle/Rect/Fan/Donut。");
            if (rule.Anchor is not (null or "Source" or "Target" or "EffectPosition")) throw new InvalidDataException($"技能{rule.ActionId}的anchor应为Source/Target/EffectPosition。");
            foreach (var size in new[] { rule.Length, rule.Width, rule.Radius })
                if (size.HasValue && (!float.IsFinite(size.Value) || size <= 0)) throw new InvalidDataException($"技能{rule.ActionId}的长度/全宽/半径必须是正数。");
            if (rule.InnerRadius.HasValue && (!float.IsFinite(rule.InnerRadius.Value) || rule.InnerRadius < 0)) throw new InvalidDataException($"技能{rule.ActionId}的内半径不能为负数。");
            if (rule.AngleDegrees.HasValue && (!float.IsFinite(rule.AngleDegrees.Value) || rule.AngleDegrees is not (> 0 and <= 360))) throw new InvalidDataException($"技能{rule.ActionId}的全角度必须在(0,360]内。");
            if (rule.SnapshotPosition && rule.FollowOwnerRotation) throw new InvalidDataException($"技能{rule.ActionId}不能同时锁定位置和跟随Owner朝向。");
        }
        return options with { SkillRules = rules };
    }

    public static ShapeInfo Apply(DraftSkillRule rule, ShapeInfo shape) => shape with
    {
        Shape = rule.Shape ?? shape.Shape,
        Length = rule.Length ?? shape.Length, Width = rule.Width ?? shape.Width,
        Radius = rule.Radius ?? shape.Radius, InnerRadius = rule.InnerRadius ?? shape.InnerRadius,
        AngleDegrees = rule.AngleDegrees ?? shape.AngleDegrees,
        AngleConflict = rule.AngleDegrees.HasValue ? false : shape.AngleConflict,
        AngleBasis = rule.AngleDegrees.HasValue ? "人工修订：" + rule.Evidence : shape.AngleBasis,
        Basis = shape.Basis + "；人工修订：" + rule.Evidence,
        Note = UpdatedNote(rule, shape.Note),
    };

    private static string UpdatedNote(DraftSkillRule rule, string note)
    {
        if (rule.AngleDegrees.HasValue) note = note.Replace("角度未知；", "", StringComparison.Ordinal).Replace("角度未知。", "", StringComparison.Ordinal);
        if (rule.InnerRadius.HasValue) note = note.Replace("内半径未知。", "", StringComparison.Ordinal);
        return note;
    }
}
