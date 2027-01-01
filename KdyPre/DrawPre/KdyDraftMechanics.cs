using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static void AppendMechanicStubs(StringBuilder b, DraftSession session)
    {
        foreach (var npc in session.NpcTypes.Where(n => n.KindRaw == 2))
        {
            b.AppendLine($"    // NPC数字DataId：{npc.DataId}（0x{npc.DataId:X}）；中文名：{Comment(npc.Name)}。");
            b.AppendLine($"    [ScriptMethod(name: {Literal("NPC [" + npc.DataId + "] 出现待补")}, eventType: EventTypeEnum.AddCombatant, eventCondition: [\"DataId:{npc.DataId}\"])]");
            b.AppendLine($"    public void NpcAdd_{npc.DataId}(Event ev, ScriptAccessory accessory)");
            b.AppendLine("    {");
            b.AppendLine("        // TODO：按本次ev.SourceId登记实例；DataId只表示类型，同类型多个分身不能合并为一个实体。");
            b.AppendLine("    }");
        }
        foreach (var status in session.Statuses)
        {
            var name = string.IsNullOrWhiteSpace(status.NameZh) ? "未知状态" : status.NameZh;
            b.AppendLine($"    // 状态数字ID：{status.Id}（0x{status.Id:X}）；中文名：{Comment(name)}。");
            b.AppendLine($"    // 采样观察：增加{status.Adds}，刷新{status.Refreshes}，移除{status.Removes}；Param：{string.Join(",", status.Params)}。");
            b.AppendLine($"    // 观测到的剩余秒数：{string.Join(",", status.RemainingSeconds.Select(Number))}；是采样值，不能直接当作完整Buff时长。");
            foreach (var kind in new[] { "StatusAdd", "StatusRemove" })
            {
                b.AppendLine($"    [ScriptMethod(name: {Literal(name + " Buff [" + status.Id + "] " + kind + " 待补")}, eventType: EventTypeEnum.{kind}, eventCondition: [\"StatusID:{status.Id}\"])]");
                b.AppendLine($"    public void {kind}_{status.Id}(Event ev, ScriptAccessory accessory)");
                b.AppendLine("    {");
                b.AppendLine(kind == "StatusAdd"
                    ? "        // TODO：用ev.TargetId关联当前目标；按DurationMilliseconds/Param和机制规则绘制，不写死匿名编号或录像玩家ID。"
                    : "        // TODO：按ev.TargetId清除这一状态对应的图形；自然到期、驱散和提前移除均需考虑。");
                b.AppendLine("    }");
            }
        }
        foreach (var group in session.Environments.GroupBy(e => e.Data.Index).OrderBy(g => g.Key))
        {
            b.AppendLine($"    // 环境控制Index：{group.Key}（KDY条件为十进制）。本片段原生参数变体：");
            foreach (var item in group)
                b.AppendLine($"    // EventId=0x{item.Data.EventId:X8}，Native.State=0x{item.Data.State:X4}，TimelineIndex=0x{item.Data.TimelineIndex:X4}，CombinedState=0x{item.Data.CombinedState:X8}，次数={item.Count}。");
            b.AppendLine($"    [ScriptMethod(name: \"环境控制 [{group.Key}] 待补\", eventType: EventTypeEnum.EnvControl, eventCondition: [\"Index:{group.Key}\"])]");
            b.AppendLine($"    public void Env_{group.Key}(Event ev, ScriptAccessory accessory)");
            b.AppendLine("    {");
            b.AppendLine("        // TODO：核对运行中ev[\"Flag\"]/ev[\"State\"]后区分激活和结束，再补场地坐标、范围、波次及清图。");
            b.AppendLine("        // 原生State/TimelineIndex保留其真实字段含义，不直接拼成未经确认的KDY Flag条件。");
            b.AppendLine("    }");
        }
    }
}
