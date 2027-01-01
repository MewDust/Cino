namespace DrawPre;

// Values are client-sheet candidates. No encounter-specific overrides are silently applied.
public static class Geometry
{
    public static readonly ShapeInfo Unknown = new("未知", null, null, null, null, null,
        "无可用范围数据", "需要按具体机制确认。");

    public static ShapeInfo Interpret(byte type, byte range, byte width, float? hitbox = null)
    {
        const string basis = "客户端 Action 表候选，未经服务器边界实测";
        var radius = hitbox.HasValue && float.IsFinite(hitbox.Value) && hitbox.Value >= 0 ? hitbox : null;
        return type switch
        {
            1 => new("单体/机制宣告", null, null, null, null, null, basis, "可能由后续 helper 技能实际结算。"),
            2 or 7 => new("圆形", null, null, range, null, null, basis, "动态扩张、附加范围等机制可能改变实际边界。"),
            3 => new("扇形（含来源判定圈）", radius.HasValue ? range + radius : null, null, null, null, null,
                basis, "角度未知；长度候选=EffectRange+来源HitboxRadius。"),
            4 => new("矩形（含来源判定圈）", radius.HasValue ? range + radius : null, width, null, null, null,
                basis, "长度候选=EffectRange+来源HitboxRadius；宽为全宽。"),
            5 => new("圆形（含来源判定圈）", null, null, radius.HasValue ? range + radius : null, null, null,
                basis, "半径候选=EffectRange+来源HitboxRadius。"),
            8 => new("冲锋矩形", null, width, null, null, null, basis, "长度取决于实际起点与终点。"),
            10 => new("月环", null, null, range, null, null, basis, "仅有外半径候选；内半径未知。"),
            11 => new("十字", range, width, null, null, null, basis, "各臂长宽及中心锚点需核对。"),
            12 => new("矩形", range, width, null, null, null, basis, "宽为全宽；锚点和中心偏移仍需核对。"),
            13 => new("扇形", range, null, null, null, null, basis, "角度未知。"),
            _ => new($"未解释 CastType={type}", null, null, null, null, null, basis, "保留原始字段，不猜测形状。"),
        };
    }
}
