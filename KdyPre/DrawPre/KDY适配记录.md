# DrawPre 0.1.0.7 KDY 适配记录

本次重新检查本机 `KodakkuAssist/ScriptCache` 中 57 份 C# 文件的事件与图形用法，并重点阅读以下案例。参考目标为本机 KodakkuAssist 1.0.2.13；案例中的副本 ID、技能 ID、坐标、策略和固定延迟没有作为通用规则写入 DrawPre。

| 案例 | 实际需要的数据或行为 | 本次适配 |
| --- | --- | --- |
| Cicero 灵视《重量级4》 | 状态ID、Param、Buff剩余时间、目标ID，以及状态移除清图；部分范围按最近/最远玩家解析 | 增加Buff汇总、StatusAdd/StatusRemove入口与注释；采样剩余时间明确区别于完整持续时间，动态选人保留待补 |
| RyougiMio《M11S》 | EnvControl的十进制Index、Flag条件、场地坐标及分段延迟 | 解码原生环境字段，按Index归类并生成入口；Flag/State的运行中对应及场地规则由作者确认 |
| RyougiMio《M11S》的物件范围 | 月环外半径与内半径分别填写；物件坐标可锁定，实例ID与DataId用途不同 | 增加按数字技能ID修订内径、形状、锚点的通道；EObj保持实例生命周期清图 |
| Usami《绝妖星乱舞P3》 | ObjectChanged的Operate、不同物件实例缓存，Owner跟随与固定Position的区别 | 保留EObj生成/移除入口，新增普通技能位置锁定选项；NPC出现入口按DataId筛选、按SourceId识别实例 |
| Usami《FRU Patch》及Veever《军工要地》的绘图辅助方法 | Fan/Rect的FixRotation、Owner、Position、InnerScale等参数必须分别处理 | 支持普通技能逐ID选择Owner朝向随动或读条面向快照，明确扇形全角度及月环内径 |

## 机制记录

新增 `mechanics.csv` 与会话的状态、环境汇总。事件包含 KDY 事件名和条件，便于直接定位 `StatusID`、`Index`、`DataId` 和十六进制头标/连线 ID。

环境数据按照当前 SDK 的16字节 `MapEffectPacket` 结构保存：EventId 位于0，State位于4，TimelineIndex位于6，Index位于8。原始字节仍保留；合并State值仅为原生字段组合，不宣称等于某个KDY字段。已有记录导入时也可解析这些原始字节。

## 草稿与修订

生成 `.rules.json` 后，可对具体数字技能ID补齐尺寸、锚点及位置/朝向模式。条目默认禁用；启用条目保留作者依据，并在草稿、明细中标注。客户端原字段及录制文件不改写。

Buff、环境和NPC出现入口只提供记录支持的条件及待补逻辑。最近/最远选人、仇恨顺序、分摊分散分工及路线分配仍需要机制规则；不会由某次命中列表自动推定完整攻略。

跨技能波次分组新增全角度、内半径、锚点和位置/朝向模式比较，减少不同范围被自动合并的情况。分组仍是片段候选，生成源码保留可编辑分组。

## 本次检查范围

仅编译插件和生成模板，没有运行测试、加载未完整记录的战斗或播放回放。NpcYell、PlayActionTimeline、ObjectEffect、VfxEvent等额外原生事件的完整采集仍需后续独立接入可靠接口。
