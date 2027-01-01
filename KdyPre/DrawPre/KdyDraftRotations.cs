using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static IEnumerable<(RotationSequence Sequence,DraftPlan Plan)> RotationPlans(DraftSession session,DraftOptions options)
    {
        foreach(var s in session.RotationSequences)
        {
            var observed=session.Skills.FirstOrDefault(x=>x.Action.Id==s.SeedAction.Id);
            if(observed==null||!KdyDraftCapture.Matches(s.SeedAction,options.SkillFilter)||
                !session.Skills.Any(x=>x.Action.Id==s.FollowActionId&&KdyDraftCapture.Matches(x.Action,options.SkillFilter)))continue;
            var p=Plan(observed,options);
            if(!p.HasDrawing||p.DrawType!="Fan"||p.Anchor!="Source"||p.FacingMode!="Cast"||p.SnapshotPosition||p.Offset!=null||p.RotationOffsetDegrees!=0||!p.SourceDataIds.Contains(s.SourceDataId)||
                options.SkillRules.Any(r=>r.Enabled&&r.ActionId==s.FollowActionId))continue;
            yield return (s,p);
        }
    }
    private static void AppendRotationFields(StringBuilder b,DraftSession session,DraftOptions options)
    {
        b.AppendLine("    [UserSetting(\"按本场方向头标与连续结算生成旋转范围候选\")] public bool EnableRotationSequences { get; set; } = true;");
        b.AppendLine("    private sealed class RotationSpec { public uint Seed, Follow, Data, Marker, MarkerData; public int Interval, Count, Duration; public float Step, HeaderOffset, Radius, Radian; }");
        b.AppendLine("    private sealed class RotationRun { public RotationSpec Spec; public float SeedRotation, Offset, ExpectedRotation; public double Started, LastHit, Until; public int Hit; public string Name; }");
        b.AppendLine("    private readonly Dictionary<ulong,RotationRun> _rotationRuns = new();");
        b.AppendLine("    private readonly Dictionary<ulong,(uint Id,uint Data,Vector3 Position,double At)> _rotationMarkers = new();");
        b.AppendLine("    private readonly RotationSpec[] _rotationSpecs = new RotationSpec[] {");
        foreach(var (s,p) in RotationPlans(session,options))
        {
            b.AppendLine($"        // 数字技能ID {s.SeedAction.Id}（{Comment(s.SeedAction.NameZh)}）→ {s.FollowActionId}（{Comment(s.FollowName)}）；同来源连续{s.Steps}次、步进{s.StepRadians*180/MathF.PI:0.###}°，头标{s.MarkerId:X4}/DataId{s.MarkerDataId}约束方向。角度只继承已知起手Omen，原始后续ID角度不改写。");
            b.AppendLine($"        new() {{ Seed={s.SeedAction.Id}u, Follow={s.FollowActionId}u, Data={s.SourceDataId}u, Marker={s.MarkerId}u, MarkerData={s.MarkerDataId}u, Interval={s.IntervalMs}, Count={s.Steps}, Duration={p.FallbackDurationMs}, Step={Float(s.StepRadians)}, HeaderOffset={Float(s.HeaderOffset)}, Radius={Float(p.Radius!.Value)}, Radian={Float(p.AngleDegrees!.Value*MathF.PI/180)} }},");
        }
        b.AppendLine("    };");
    }
    private static void AppendRotationMethods(StringBuilder b)=>b.AppendLine("""

    private void ResetRotationStateLocked() { _rotationRuns.Clear(); _rotationMarkers.Clear(); _castFacings.Clear(); }
    private static float RotationDelta(float a) => (float)Math.IEEERemainder(a,Math.PI*2);
    private void ClearRotationLocked(ulong source,ScriptAccessory accessory)
    {
        if (_rotationRuns.Remove(source,out var run) && run.Name!=null) accessory.Method.RemoveDraw("^"+run.Name+"$");
    }
    [ScriptMethod(name:"旋转范围方向头标关联",eventType:EventTypeEnum.TargetIcon,userControl:false)]
    public void TrackRotationMarker(Event ev,ScriptAccessory accessory)
    {
        lock(_gate)
        {
            if(_disposed || _rotationSpecs.Length==0)return;
            var target=ev.TargetId!=0 && ev.TargetId!=0xE0000000?ev.TargetId:ev.SourceId;
            var hadMarker=_rotationMarkers.Remove(target,out var prior);
            var ids=new HashSet<uint>();foreach(var s in _rotationSpecs)ids.Add(s.Marker);
            if(!TryPreviewNumber(ev["Id"],ids,out var id)||!ids.Contains(id))
            {
                if(hadMarker)foreach(var source in new List<ulong>(_rotationRuns.Keys))
                    if(TrySnapshotPosition(accessory,source,out var p)&&Vector3.Distance(p,prior.Position)<=.75f)ClearRotationLocked(source,accessory);
                return;
            }
            foreach(var obj in accessory.Data.Objects)
                if(obj.Address!=0 && (obj.GameObjectId==target||obj.EntityId==target))
                { _rotationMarkers[target]=(id,obj.DataId,obj.Position,DraftNowMs()); break; }
        }
    }
    [ScriptMethod(name:"连续旋转起手采集",eventType:EventTypeEnum.StartCasting,userControl:false)]
    public void TrackRotationCast(Event ev,ScriptAccessory accessory)
    {
        lock(_gate)
        {
            if(_disposed || _rotationSpecs.Length==0)return;
            var now=DraftNowMs(); ClearRotationLocked(ev.SourceId,accessory);
            if(!DraftSkillAllowed(ev.ActionId))return;
            foreach(var spec in _rotationSpecs)
                if(ev.ActionId==spec.Seed && SourceTypeKey(ev,accessory)==spec.Data.ToString(CultureInfo.InvariantCulture) && float.IsFinite(ev.SourceRotation))
                {
                    var duration=ReadDurationMs(ev,spec.Duration);if(duration<=0)return;
                    RegisterCastFacing(ev,accessory,now,duration);
                    _rotationRuns[ev.SourceId]=new() {Spec=spec,SeedRotation=ev.SourceRotation,Started=now,LastHit=now,Until=now+duration+1000};
                    break;
                }
        }
    }
    [ScriptMethod(name:"连续旋转按实际结算推进下一轮",eventType:EventTypeEnum.ActionEffect,userControl:false)]
    public void AdvanceRotation(Event ev,ScriptAccessory accessory)
    {
        lock(_gate)
        {
            if(_disposed || !_rotationRuns.TryGetValue(ev.SourceId,out var run))return;
            var now=DraftNowMs(); var spec=run.Spec;
            if(run.Hit==0)
            {
                if(ev.ActionId!=spec.Seed)return;
                if(now<run.Until-1050)return; // old seed effect cannot consume a new cast
                if(now>run.Until||!TrySnapshotPosition(accessory,ev.SourceId,out var origin)) {ClearRotationLocked(ev.SourceId,accessory);return;}
                var marker=false;
                foreach(var m in _rotationMarkers.Values)
                    if(m.Id==spec.Marker&&m.Data==spec.MarkerData&&Math.Abs(m.At-run.Started)<=300&&now-m.At>=0&&now-m.At<=10000&&Vector3.Distance(origin,m.Position)<=.75f)marker=true;
                run.SeedRotation=ResolveCastFacing(ev.SourceId,run.SeedRotation);
                run.Offset=RotationDelta(run.SeedRotation-ev.SourceRotation);
                if(!marker||!float.IsFinite(run.Offset)||Math.Abs(RotationDelta(run.Offset-spec.HeaderOffset))>.05f)
                {ClearRotationLocked(ev.SourceId,accessory);return;}
            }
            else
            {
                if(ev.ActionId!=spec.Follow)return;
                if(now-run.LastHit<spec.Interval-250)return; // per-target duplicate packet cannot advance the sequence
                if(now>run.Until+250||!float.IsFinite(ev.SourceRotation)||Math.Abs(RotationDelta(ev.SourceRotation+run.Offset-run.ExpectedRotation))>.05f)
                {ClearRotationLocked(ev.SourceId,accessory);return;}
            }
            if(run.Name!=null)accessory.Method.RemoveDraw("^"+run.Name+"$");
            if(run.Hit>=spec.Count) { _rotationRuns.Remove(ev.SourceId); return; }
            run.Hit++;run.LastHit=now;run.Until=now+spec.Interval;
            run.ExpectedRotation=RotationDelta(ev.SourceRotation+run.Offset+spec.Step);
            if(!EnableRanges||!EnableRotationSequences)return;
            var dp=accessory.Data.GetDefaultDrawProperties();
            run.Name=Prefix+"Rotation_"+ev.SourceId.ToString("X")+"_"+spec.Follow;
            dp.Name=run.Name;dp.Owner=ev.SourceId;dp.FixRotation=true;dp.Rotation=run.ExpectedRotation;
            dp.Scale=new Vector2(spec.Radius);dp.Radian=spec.Radian;dp.Color=accessory.Data.DefaultDangerColor;dp.Delay=0;dp.DestoryAt=int.MaxValue;
            accessory.Method.SendDraw(DrawModeEnum.Default,DrawTypeEnum.Fan,dp);
        }
    }
    private void UpdateRotationRangesLocked(double now,ScriptAccessory accessory)
    {
        if(_rotationRuns.Count==0&&_rotationMarkers.Count==0)return;
        foreach(var source in new List<ulong>(_rotationRuns.Keys))
        {
            var run=_rotationRuns[source];
            if(now>run.Until+250 || !TrySnapshotPosition(accessory,source,out _)) {ClearRotationLocked(source,accessory);continue;}
            if(run.Name!=null && (now>=run.Until||!EnableRanges||!EnableRotationSequences))accessory.Method.RemoveDraw("^"+run.Name+"$");
        }
        foreach(var key in new List<ulong>(_rotationMarkers.Keys))if(now-_rotationMarkers[key].At>10000)_rotationMarkers.Remove(key);
    }
""");
}
