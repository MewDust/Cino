using System.Numerics;

namespace DrawPre;

public sealed record EObjRangeEvidence(EntityInfo Object, ActionInfo Action, string Association,
    float? Distance, bool DirectAssociation, string Trigger, byte? ActiveState)
{
    public ShapeInfo Range => Action.Shape;
    public string Note => "AOE尺寸来自关联技能；物件HitboxRadius和ModelScale不是AOE半径。空间邻近仅是候选关联。";
}

public sealed record EObjDraft(EntityInfo Object, EObjRangeEvidence[] Ranges, int Instances, byte[] States);

public sealed class EObjRangeTracker
{
    public int TypeCount => types.Count;
    private readonly Dictionary<string, EntityInfo> active = [];
    private readonly Dictionary<uint, EntityInfo> types = [];
    private readonly Dictionary<uint, HashSet<string>> instances = [];
    private readonly Dictionary<uint, HashSet<byte>> states = [];
    private readonly Dictionary<uint, Dictionary<string, EObjRangeEvidence>> ranges = [];

    public void Reset() { active.Clear(); types.Clear(); instances.Clear(); states.Clear(); ranges.Clear(); }
    public void ObserveEntity(TimelineEvent e)
    {
        if (e.Type == "SegmentStart") { active.Clear(); return; }
        if (e.Type == "EObjRange") return;
        foreach (var obj in new[] { e.Entity, e.Source, e.Target })
        {
            if (obj is not { IsEObj: true, DataId: > 0 }) continue;
            var key = Key(obj);
            types[obj.DataId] = obj;
            if (e.Type is "EntityDespawnObserved" or "EObjRemoveObserved") { active.Remove(key); continue; }
            active[key] = obj;
            if (!instances.TryGetValue(obj.DataId, out var seen)) instances[obj.DataId] = seen = [];
            seen.Add(key);
            if (obj.EventState.HasValue)
            {
                if (!states.TryGetValue(obj.DataId, out var known)) states[obj.DataId] = known = [];
                known.Add(obj.EventState.Value);
            }
        }
    }

    public EObjRangeEvidence[] Associate(TimelineEvent e)
    {
        if (e.Type is not ("StartCasting" or "ActionEffect") || e.Action is not { ActionType: 1 } action) return [];
        var direct = active.Values.Where(o => Match(o, e.SourceId)).ToArray();
        if (direct.Length > 0) return Save(direct.Select(o => new EObjRangeEvidence(o, action, "来源实体直接关联", 0, true, e.Type, o.EventState)));
        var points = new[] { e.EffectPosition, e.Source?.Position }.Where(p => p != null).Cast<Point>()
            .Where(p => float.IsFinite(p.X) && float.IsFinite(p.Z)).ToArray();
        var matches = active.Values.Where(o => o.Position != null).Select(o =>
            (Object: o, Distance: points.Length == 0 ? float.PositiveInfinity : points.Min(p => Vector2.Distance(new(p.X,p.Z), new(o.Position!.X,o.Position.Z)))))
            .Where(x => x.Distance <= .75f).OrderBy(x => x.Distance).Take(8).ToArray();
        return Save(matches.Select(x => new EObjRangeEvidence(x.Object, action,
            Match(x.Object,e.TargetId) ? "目标与位置相符" : "空间邻近候选", x.Distance,
            Match(x.Object,e.TargetId), e.Type, x.Object.EventState)));
    }

    private EObjRangeEvidence[] Save(IEnumerable<EObjRangeEvidence> observations)
    {
        var result = observations.ToArray();
        foreach (var e in result)
        {
            var id = e.Object.DataId;
            if (!ranges.TryGetValue(id, out var known)) ranges[id] = known = [];
            var key = $"{e.Action.Id}/{e.ActiveState}/{e.Association}/{e.Range}";
            known[key] = e;
        }
        return result;
    }

    public EObjDraft[] Snapshot() => types.Values.OrderBy(o=>o.DataId).Select(o=>new EObjDraft(o,
        ranges.TryGetValue(o.DataId,out var r) ? r.Values.ToArray() : [],
        instances.TryGetValue(o.DataId,out var i) ? i.Count : 0,
        states.TryGetValue(o.DataId,out var s) ? s.Order().ToArray() : [])).ToArray();
    private static bool Match(EntityInfo obj,string? id) => id != null && Ids.Valid(Ids.Parse(id)) && (obj.EntityId==id || obj.GameObjectId==id);
    private static string Key(EntityInfo o) => Ids.Valid(Ids.Parse(o.EntityId)) ? "N"+o.EntityId :
        o.LayoutId is >0 ? $"L{o.LayoutId}/{o.DataId}" : o.GameObjectId != null ? "G"+o.GameObjectId : "K"+o.Key;
}
