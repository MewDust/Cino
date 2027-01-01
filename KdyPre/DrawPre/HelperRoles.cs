namespace DrawPre;

public sealed record HelperRoleSummary(uint DataId,string Name,string[] Roles,uint[] ActionIds,uint[] TetherIds,
    uint[] RelatedRangeIds,int RelationSamples,string Evidence);

internal static class HelperRoles
{
    public static HelperRoleSummary[] Build(EntityInfo[] entities,DraftSkill[] skills,EnvironmentRangeLayout[] layouts,AppearanceRange[] appearances)
    {
        var links=layouts.SelectMany(l=>l.Helpers.Select(h=>(Layout:l,Link:h))).ToArray();
        var ids=entities.Where(e=>e.KindRaw==2 && e.Targetable!=true).Select(e=>e.DataId)
            .Concat(links.SelectMany(x=>new[]{x.Link.SourceDataId,x.Link.TargetDataId})).Distinct().Where(id=>id>0);
        return ids.Order().Select(id=>
        {
            var entity=entities.FirstOrDefault(e=>e.DataId==id);
            var actions=skills.Where(s=>s.SourceDataIds.Contains(id)).ToArray();
            var relation=links.Where(x=>x.Link.SourceDataId==id || x.Link.TargetDataId==id).ToArray();
            var appear=appearances.Where(p=>p.DataId==id).ToArray();
            var roles=new List<string>();
            if(actions.Length>0) roles.Add("技能/范围结算来源");
            if(appear.Length>0) roles.Add("出现即范围候选");
            if(relation.Length>0) roles.Add("环境危险区交换/连线前置信号");
            if(roles.Count==0) roles.Add("尚未关联作用");
            var ranges=actions.Where(s=>s.Action.CastType is 2 or 3 or 4 or 5 or 7 or 10 or 12 or 13).Select(s=>s.Action.Id)
                .Concat(relation.Select(x=>x.Layout.Action.Id)).Distinct().Order().ToArray();
            return new HelperRoleSummary(id,entity?.Name??"",roles.ToArray(),actions.Select(s=>s.Action.Id).Order().ToArray(),
                relation.Select(x=>x.Link.Id).Distinct().Order().ToArray(),ranges,relation.Select(x=>x.Layout).Distinct().Sum(l=>l.Samples)+appear.Sum(p=>p.Samples),
                relation.Length>0 ? "本场完整环境状态、helper双方DataId/位置及连线共同对应后续范围；不是仅按名称或邻近猜测。"
                : appear.Length>0 ? "本场实体出现、位置与同实例后续读条直接关联；短读条接管，物件消失清理。"
                : actions.Length>0 ? "本场技能事件直接以此DataId实体为来源；是否可提前到出现时绘制，须另有激活证据。"
                : "仅观察到实体，尚无可证明的范围或机制关系。");
        }).ToArray();
    }
}
