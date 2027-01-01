# KdyPre / DrawPre

DrawPre 是用于 KDY 绘制开发的 ARR 数据记录插件，支持卫月 API 15 / .NET 10。记录非玩家技能、范围候选、NPC/EObj、点名、连线和状态/Buff，并根据已记录片段生成 KDY 绘制草稿。

当前版本：**0.1.0.6**。新增标准 Omen 扇形全角度解析，保留角度依据；支持旧记录重新生成时补全已保存的 Omen 路径。草稿支持分波显示、读条结束或 EObj 结束清图，以及跳过单次全场 AOE。

## 安装

在卫月的自定义插件仓库中添加统一地址：

```text
https://raw.githubusercontent.com/MewDust/Cino/main/pluginmaster.json
```

保存并刷新插件列表，搜索 **DrawPre** 后安装。输入 `/drawpre` 打开界面。该地址也提供同仓库的[海豹助手](../DigPlugins/)。

也可以[下载完整插件包](./DrawPre-0.1.0.6.zip)，解压后通过卫月开发插件设置加载 `DrawPre.dll`，保留同目录的 JSON 等文件。

## 使用与范围

在机制开始前启动记录，结束后停止保存。在“KDY草稿”页选择当前记录或已有记录目录，可按中文名或数字技能 ID 筛选并生成 `.cs` 脚本。

玩家侧独立事件只保留匿名点名、连线和 Buff；玩家技能、独立实体和移动事件不记录。怪物技能目标列表、附带实体快照和原始参数中的玩家引用按要求保留。

范围和角度属于客户端数据候选。自定义预兆、角度冲突、未知形状或不完整机制会保留 TODO；插件完成保存不代表已完整记录整场。本版已编译，未运行回放验证。

详细说明见 [DrawPre/README.md](./DrawPre/README.md)。

## 源码与构建

- [DrawPre/](./DrawPre/)：插件源码、项目、测试源码及构建脚本。
- [DrawPre-0.1.0.6.zip](./DrawPre-0.1.0.6.zip)：编译完成的安装包，包含 DLL、插件清单、依赖清单、PDB 和说明。
- [pluginmaster.json](./pluginmaster.json)：统一清单的兼容入口，与仓库根目录清单一致，包含两个插件；安装与更新地址固定到对应安装包的 Git 提交。

安装 .NET 10 SDK 和国服卫月开发文件后，在 `DrawPre` 目录运行：

```powershell
.\build.ps1
```

输出 DLL 位于 `DrawPre/bin/Release/DrawPre.dll`，安装包位于 `DrawPre/dist/`。构建脚本只编译和打包，不运行测试或读取录像。

本目录与仓库根目录的 `DigPlugins/` 同级，项目、源码及安装包分别管理，卫月内使用同一个仓库地址。原先的 `KdyPre/pluginmaster.json` 地址继续可用，也会显示两个插件。
