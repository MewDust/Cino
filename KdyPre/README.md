# KdyPre / DrawPre

DrawPre 是用于 KDY 绘制开发的 ARR 数据记录插件，支持卫月 API 15 / .NET 10。记录非玩家技能、范围候选、NPC/EObj、点名、连线和状态/Buff，并根据已记录片段生成 KDY 绘制草稿。

当前版本：**0.1.0.18**。采用 [uimoe](https://github.com/metdxt/uimoe) 原版不透明波点背景，保留粗描边、贴纸阴影、胶带卡片、猫咪和七色主题，移除毛玻璃。可见装饰继续动画，离屏、滚动和隐藏时暂停。界面按录制/空闲状态调整刷新，插件加载时后台预热页面、字体和首页，关闭后保留缓存，隐藏时暂停轮询；技能列表增量传输，仅更新变化单元格，避免持续录制时重建整页表格；详情保留完整字段。左侧导航栏外支持拖动窗口，控件保留交互。运行及生成均无需本机ScriptCache，绘制依据见 [KDY适配记录](./DrawPre/KDY适配记录.md)。

## 安装

在卫月的自定义插件仓库中添加统一地址：

```text
https://raw.githubusercontent.com/MewDust/Cino/main/pluginmaster.json
```

保存并刷新插件列表，搜索 **DrawPre** 后安装。输入 `/drawpre` 打开界面。该地址也提供同仓库的[海豹助手](../DigPlugins/)。

也可以[下载完整插件包](./DrawPre-0.1.0.18.zip)，解压后通过卫月开发插件设置加载 `DrawPre.dll`，保留 `UIRoot/` 及包内其他文件。网页使用卫月内置 WebView，不需要外部浏览器或单独启动网页服务。

## 使用与范围

在机制开始前启动记录，结束后停止保存。在“KDY草稿”页选择当前记录或已有记录目录，可按中文名或数字技能 ID 筛选并生成 `.cs` 脚本。

玩家侧独立事件只保留匿名点名、连线和 Buff；玩家技能、独立实体和移动事件不记录。怪物技能目标列表、附带实体快照和原始参数中的玩家引用按要求保留。

范围和角度属于客户端数据候选。自定义预兆、角度冲突、未知形状或不完整机制会保留 TODO；插件完成保存不代表已完整记录整场。本版进行合成逻辑检查及编译，未在游戏内验收。

详细说明见 [DrawPre/README.md](./DrawPre/README.md)。

## 源码与构建

- [DrawPre/](./DrawPre/)：插件源码、项目、测试源码及构建脚本。
- [DrawPre-0.1.0.18.zip](./DrawPre-0.1.0.18.zip)：完整安装包，包含插件、清单、网页资源、MIT 授权、PDB 和说明。
- [根目录 pluginmaster.json](../pluginmaster.json)：唯一的卫月仓库清单，包含两个插件；安装与更新地址固定到对应安装包的 Git 提交。

安装 .NET 10 SDK 和国服卫月开发文件后，在 `DrawPre` 目录运行：

```powershell
.\build.ps1
```

输出 DLL 位于 `DrawPre/bin/Release/DrawPre.dll`，安装包位于 `DrawPre/dist/`。构建脚本只编译和打包，不运行测试或读取录像。

本目录与仓库根目录的 `DigPlugins/` 同级，项目、源码及安装包分别管理，卫月内只使用仓库根目录的统一地址。
