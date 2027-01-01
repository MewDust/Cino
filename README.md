# Cino 卫月插件仓库

一个仓库地址即可安装 **海豹助手** 和 **DrawPre**。两个插件的源码、资源与安装包分别保存在独立文件夹中。

## 安装

在卫月设置的“自定义插件仓库”中添加这一个地址：

```text
https://raw.githubusercontent.com/MewDust/Cino/main/pluginmaster.json
```

保存并刷新插件列表，即可搜索、安装或更新两个插件。只需添加上述一个地址。

| 插件 | 当前版本 | 用途 | 文件夹 |
| --- | --- | --- | --- |
| 海豹助手（AutoTreasureHunt） | 1.0.8.5 | 藏宝图流程、补图、传送、寻路及孤树无援辅助 | [DigPlugins/](./DigPlugins/) |
| DrawPre | 0.1.0.6 | ARR 绘制开发数据记录、范围候选和 KDY 草稿生成 | [KdyPre/](./KdyPre/) |

两个安装包均面向卫月 API 15。

## 文件分类

```text
Cino/
├─ pluginmaster.json           统一卫月仓库清单
├─ DigPlugins/                 海豹助手
│  ├─ AutoTreasureHunt.csproj   项目与同目录源码
│  ├─ Resources/               插件资源
│  └─ AutoTreasureHunt-*.zip    安装包
└─ KdyPre/                     DrawPre
   ├─ DrawPre/                 源码与构建脚本
   └─ DrawPre-*.zip            安装包
```

## 地址切换

已添加过旧链接的用户，请在卫月自定义插件仓库设置中删除旧条目，添加上述统一地址，再刷新插件列表。以后只使用根目录的统一地址。

## 更新清单

只维护根目录的 `pluginmaster.json`。两个插件分别保留自己的 `InternalName`、版本号及安装包地址；下载链接固定到实际包含该版本安装包的 Git 提交。

更新插件版本时，将对应文件夹的新安装包与根目录清单一并提交。
