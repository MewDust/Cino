using System.Numerics;

namespace DrawPre;

internal static class RangeAnchor
{
    public static string Resolve(TimelineEvent e)
    {
        if (e.EffectPosition is { } point && float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z))
        {
            if (e.Source?.Position is { } source && Vector3.Distance(source.Vector, point.Vector) <= .5f) return "Source";
            if (e.TargetId != e.SourceId && Ids.Valid(Ids.Parse(e.TargetId ?? "")) &&
                e.Target?.Position is { } target && Vector3.Distance(target.Vector, point.Vector) <= .5f) return "Target";
            // A real off-source ground position outranks self-target identity.
            // Near-zero packet placeholders need corroboration from an actor position.
            if (point.Vector.LengthSquared() >= .01f) return "EffectPosition";
        }
        return Ids.Valid(Ids.Parse(e.SourceId ?? "")) && e.SourceId == e.TargetId ? "Source" : "Unknown";
    }
}
