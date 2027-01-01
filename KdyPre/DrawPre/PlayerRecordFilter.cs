using System.Globalization;
using System.Numerics;

namespace DrawPre;

// Anonymous mechanic references are separate from preserved NPC evidence.
// Raw target lists, entity snapshots and parameters may still refer to players.
public sealed class PlayerRecordFilter(Func<ulong,EntityInfo?>? resolve = null)
{
    private readonly Dictionary<ulong,(byte Kind,uint Owner)> known = [];
    private readonly Dictionary<ulong,string> aliases = [];
    private readonly HashSet<string> names = new(StringComparer.Ordinal);
    private int nextAlias;

    public void Reset() { known.Clear(); aliases.Clear(); names.Clear(); nextAlias=0; }

    public void Remember(EntityInfo? entity)
    {
        if(entity==null) return;
        var ids=new[]{Ids.Parse(entity.EntityId),Ids.Parse(entity.GameObjectId??"")}.Where(Ids.Valid).Distinct().ToArray();
        foreach(var id in ids)
        {
            if(entity.KindRaw!=0 || !known.ContainsKey(id)) known[id]=(entity.KindRaw,entity.OwnerId);
        }
        if(entity.KindRaw!=1) return;
        if(!string.IsNullOrWhiteSpace(entity.Name)) names.Add(entity.Name);
        if(ids.Length==0) return;
        var alias=ids.Select(id=>aliases.GetValueOrDefault(id)).FirstOrDefault(a=>a!=null) ?? NewAlias("Player");
        foreach(var id in ids) aliases[id]=alias;
    }

    public void Remember(TimelineEvent e) { Remember(e.Entity); Remember(e.Source); Remember(e.Target); }

    public bool IsPlayerSide(EntityInfo? entity) => entity!=null && (entity.KindRaw==1 ||
        IsPlayerSide(Ids.Parse(entity.EntityId),entity) || (Ids.Valid(entity.OwnerId) && IsPlayerSide(entity.OwnerId)));

    public bool IsPlayerSide(ulong id,EntityInfo? entity=null)
    {
        Remember(entity);
        var seen=new HashSet<ulong>();
        for(var depth=0;depth<8 && Ids.Valid(id) && seen.Add(id);depth++)
        {
            if(!known.TryGetValue(id,out var actor))
            {
                var current=resolve?.Invoke(id);
                Remember(current);
                if(!known.TryGetValue(id,out actor)) return false;
            }
            if(actor.Kind==1) return true;
            id=actor.Owner;
        }
        return false;
    }

    public string? PublicId(string? id,EntityInfo? entity=null)
    {
        if(id==null) return null;
        Remember(entity);
        var value=Ids.Parse(id);
        if(!Ids.Valid(value)) return id.StartsWith("Player_",StringComparison.Ordinal) || id.StartsWith("Entity_",StringComparison.Ordinal) ? id : null;
        if(IsPlayerSide(value))
        {
            if(!aliases.TryGetValue(value,out var alias)) aliases[value]=alias=NewAlias("Player");
            return alias;
        }
        // Mechanic references can be players absent from the object table.
        if(!known.TryGetValue(value,out var info) || info.Kind==0)
        {
            if(!aliases.TryGetValue(value,out var alias)) aliases[value]=alias=NewAlias("Entity");
            return alias;
        }
        return Ids.Hex(value);
    }

    public EntityInfo? ExportEntity(EntityInfo? e)
    {
        if(e==null || IsPlayerSide(e)) return null;
        return e;
    }

    public TimelineEvent? Apply(TimelineEvent e)
    {
        Remember(e);
        var sourcePlayer=e.SourceIsPlayer || IsPlayerSide(Ids.Parse(e.SourceId??""),e.Source);
        var targetPlayer=e.TargetIsPlayer || IsPlayerSide(Ids.Parse(e.TargetId??""),e.Target);
        var mechanic=e.Type=="TargetIcon" || e.Type.StartsWith("Tether",StringComparison.Ordinal) || e.Type.StartsWith("Status",StringComparison.Ordinal);
        if(e.Entity!=null && IsPlayerSide(e.Entity)) return null;
        if(sourcePlayer && !mechanic) return null;
        if(e.Type=="PlayerSpawnPacket") return null;
        if(e.Action is {IsPlayerAction:true} || e.Action is {IsAutoAttack:true}) return null;
        var hint=e.RangeAnchorHint ?? AnchorHint(e);
        var playerTargets=e.PlayerTargetCount;
        if(e.Targets!=null)
            playerTargets=Math.Max(playerTargets,e.Targets.Count(t=>IsPlayerSide(Ids.Parse(t.TargetId))));

        // Keep NPC/environment evidence intact, including player targets and snapshots.
        // Only independent player-side events are filtered above.
        if(!mechanic)
            return e with
            {
                SourceIsPlayer=sourcePlayer,TargetIsPlayer=targetPlayer,PlayerTargetCount=playerTargets,
                RangeAnchorHint=hint,Note=e.Note==null?null:ScrubText(e.Note),
                Playback=e.Playback==null?null:ScrubClock(e.Playback),
            };

        // Mechanics use anonymous top-level references, but their original parameters
        // are evidence and are preserved even when they contain a player reference.
        return e with
        {
            SourceId=PublicId(e.SourceId,e.Source),
            TargetId=PublicId(e.TargetId,e.Target),
            Source=ExportEntity(e.Source),Target=ExportEntity(e.Target),Entity=ExportEntity(e.Entity),
            SourceIsPlayer=sourcePlayer,TargetIsPlayer=targetPlayer,PlayerTargetCount=playerTargets,
            RangeAnchorHint=hint,Note=e.Note==null?null:ScrubText(e.Note),
            Playback=e.Playback==null?null:ScrubClock(e.Playback),
        };
    }

    public ClockStamp ScrubClock(ClockStamp stamp) => stamp with {ReplayTitle=ScrubText(stamp.ReplayTitle)};

    public string ScrubText(string text)
    {
        foreach(var name in names.OrderByDescending(n=>n.Length)) text=text.Replace(name,"（玩家）",StringComparison.Ordinal);
        foreach(var (id,kind) in known)
        {
            if(kind.Kind!=1) continue;
            text=text.Replace(id.ToString("X8",CultureInfo.InvariantCulture),"（玩家）",StringComparison.OrdinalIgnoreCase);
            text=text.Replace(id.ToString(CultureInfo.InvariantCulture),"（玩家）",StringComparison.Ordinal);
        }
        return text;
    }

    private string NewAlias(string kind) => $"{kind}_{++nextAlias:00}";
    private string? AnchorHint(TimelineEvent e)
    {
        if(e.Type!="StartCasting") return null;
        if(e.SourceId!=null && e.SourceId==e.TargetId) return "Source";
        var point=e.EffectPosition;
        if(point==null) return null;
        var target=e.Target?.Position!=null ? e.Target : resolve?.Invoke(Ids.Parse(e.TargetId??""));
        if(target?.Position!=null && Vector3.Distance(point.Vector,target.Position.Vector)<=.5f) return "Target";
        var source=e.Source?.Position!=null ? e.Source : resolve?.Invoke(Ids.Parse(e.SourceId??""));
        if(source?.Position!=null && Vector3.Distance(point.Vector,source.Position.Vector)<=.5f) return "Source";
        return null;
    }
}
