using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static CastFacingRelation[] FacingRelations(DraftSession session,DraftOptions options)
    {
        bool Compatible(uint id,uint data)
        {
            var skill=session.Skills.FirstOrDefault(s=>s.Action.Id==id);
            if(skill==null||!KdyDraftCapture.Matches(skill.Action,options.SkillFilter)||options.SkillRules.Any(r=>r.Enabled&&r.ActionId==id))return false;
            var p=Plan(skill,options);
            return p.HasDrawing&&p.DrawType is "Fan" or "Rect"&&p.FacingMode=="Cast"&&p.SourceDataIds.Contains(data);
        }
        return session.CastFacingRelations.Where(r=>Compatible(r.ActionId,r.SourceDataId)&&Compatible(r.OtherActionId,r.OtherDataId)).ToArray();
    }
    private static void AppendFacingFields(StringBuilder b,DraftSession session,DraftOptions options)
    {
        b.AppendLine("    private sealed class CastFacingSpec { public uint Action, Data, OtherAction, OtherData; public float Relative, Offset; }");
        b.AppendLine("    private sealed class CastFacingSample { public uint Action, Data; public float Rotation; public Vector3 Position; public double At, Until; }");
        b.AppendLine("    private readonly Dictionary<ulong,CastFacingSample> _castFacings = new();");
        b.AppendLine("    private readonly CastFacingSpec[] _castFacingSpecs = new CastFacingSpec[] {");
        foreach(var r in FacingRelations(session,options))
        {
            b.AppendLine($"        // 数字技能ID {r.ActionId} 对照 {r.OtherActionId}；本场{r.Samples}组同位同时读条：包内方向不同、对象朝向相同。仅运行时也发生同向快照时启用观测偏移，原本正确的前方或独立包方向不叠加修正。");
            b.AppendLine($"        new() {{Action={r.ActionId}u,Data={r.SourceDataId}u,OtherAction={r.OtherActionId}u,OtherData={r.OtherDataId}u,Relative={Float(r.RelativeRadians)},Offset={Float(r.ObjectOffset)}}},");
        }
        b.AppendLine("    };");
    }
    private static void AppendFacingMethods(StringBuilder b)=>b.AppendLine("""

    private void RegisterCastFacing(Event ev,ScriptAccessory accessory,double now,int duration)
    {
        if(_castFacingSpecs.Length==0||!float.IsFinite(ev.SourceRotation))return;
        uint data=0;var key=SourceTypeKey(ev,accessory);uint.TryParse(key,out data);
        var needed=false;foreach(var spec in _castFacingSpecs)if(spec.Action==ev.ActionId&&spec.Data==data)needed=true;
        if(!needed||!TrySnapshotPosition(accessory,ev.SourceId,out var position))return;
        if(_castFacings.TryGetValue(ev.SourceId,out var prior)&&prior.Action==ev.ActionId&&now-prior.At<50)return;
        _castFacings[ev.SourceId]=new(){Action=ev.ActionId,Data=data,Rotation=ev.SourceRotation,Position=position,At=now,Until=now+duration+1500};
    }
    private float ResolveCastFacing(ulong source,float raw)
    {
        if(!_castFacings.TryGetValue(source,out var own))return raw;
        float? corrected=null;
        foreach(var spec in _castFacingSpecs)
        {
            if(spec.Action!=own.Action||spec.Data!=own.Data)continue;
            foreach(var pair in _castFacings)
            {
                var other=pair.Value;
                if(pair.Key==source||other.Action!=spec.OtherAction||other.Data!=spec.OtherData||Math.Abs(own.At-other.At)>150||Vector3.Distance(own.Position,other.Position)>.5f)continue;
                var relative=RotationDelta(own.Rotation-other.Rotation);
                if(Math.Abs(RotationDelta(relative-spec.Relative))<.05f)return raw; // backend already supplies distinct packet directions
                if(Math.Abs(relative)>.02f)return raw; // unmatched facing relation must not be corrected
                var value=RotationDelta(raw+spec.Offset);
                if(corrected.HasValue&&Math.Abs(RotationDelta(corrected.Value-value))>.02f)return raw;
                corrected=value;
            }
        }
        return corrected??raw;
    }
    private void UpdateCastFacings(double now)
    {
        if(_castFacings.Count==0)return;
        foreach(var source in new List<ulong>(_castFacings.Keys))if(now>_castFacings[source].Until)_castFacings.Remove(source);
    }
""");
}
