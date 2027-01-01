using System.Globalization;

namespace DrawPre;

// Only standard, explicitly angle-labelled fan resources are interpreted.
// Instance/animation numbers in custom resources are not geometry evidence.
public static class OmenGeometry
{
    private static readonly string[] FanPrefixes = ["gl_fan", "bl_fan", "er_gl_fan", "er_bl_fan"];

    public static ActionInfo Complete(ActionInfo action) => action.CastType is 3 or 13
        ? action with { Shape = Complete(action, action.Shape) } : action;

    public static ShapeInfo Complete(ActionInfo action, ShapeInfo shape)
    {
        if (action.CastType is not (3 or 13)) return shape;
        var paths = new (string Label, string? Path)[]
        {
            ($"Omen[{action.OmenId}].Path", action.OmenPath),
            ($"Omen[{action.OmenId}].PathAlly", action.OmenAllyPath),
            ($"OmenAlt[{action.OmenAltId}].Path", action.OmenAltPath),
            ($"OmenAlt[{action.OmenAltId}].PathAlly", action.OmenAltAllyPath),
        };
        var evidence = paths.Where(p => !string.IsNullOrWhiteSpace(p.Path))
            .Select(p => (p.Label, Path: p.Path!, Angle: ReadFanAngle(p.Path))).ToArray();
        var parsed = evidence.Where(p => p.Angle.HasValue).ToArray();
        var angles = parsed.Select(p => p.Angle!.Value).Distinct().ToArray();
        var basis = string.Join("；", parsed.Select(p => $"{p.Label}={p.Path} → 全角 {p.Angle:0.###}°"));

        if (shape.AngleConflict || angles.Length > 1 || (angles.Length == 1 && shape.AngleDegrees.HasValue &&
            (!float.IsFinite(shape.AngleDegrees.Value) || MathF.Abs(shape.AngleDegrees.Value - angles[0]) > .01f)))
            return shape with
            {
                AngleDegrees = null, AngleConflict = true,
                AngleBasis = shape.AngleConflict ? shape.AngleBasis : "角度证据冲突；" + basis +
                    (shape.AngleDegrees.HasValue ? $"；原记录全角={shape.AngleDegrees.Value:0.###}°" : ""),
            };

        if (angles.Length == 1)
            return shape with
            {
                AngleDegrees = angles[0], AngleBasis = basis,
                Note = shape.Note.Replace("角度未知；", "", StringComparison.Ordinal)
                    .Replace("角度未知。", "", StringComparison.Ordinal),
            };

        if (shape.AngleDegrees is > 0 and <= 360 && float.IsFinite(shape.AngleDegrees.Value))
            return shape with { AngleBasis = shape.AngleBasis.Length > 0 ? shape.AngleBasis : "原记录提供的扇形全角度；无可解析Omen命名佐证。" };

        return shape with
        {
            AngleDegrees = null,
            AngleBasis = evidence.Length == 0 ? "未记录Omen资源路径，无法解析扇形全角度。" :
                "Omen未匹配标准扇形角度命名；" + string.Join("；", evidence.Select(p => $"{p.Label}={p.Path}")),
        };
    }

    private static float? ReadFanAngle(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 1024) return null;
        var name = path.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        if (name.EndsWith(".avfx", StringComparison.OrdinalIgnoreCase)) name = name[..^5];
        foreach (var prefix in FanPrefixes)
        {
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var end = prefix.Length;
            while (end < name.Length && char.IsAsciiDigit(name[end])) end++;
            var digits = end - prefix.Length;
            if (digits is not (2 or 3) || (end < name.Length && name[end] != '_')) return null;
            return int.TryParse(name.AsSpan(prefix.Length, digits), NumberStyles.None, CultureInfo.InvariantCulture, out var angle)
                && angle is > 0 and <= 360 ? angle : null;
        }
        return null;
    }
}
