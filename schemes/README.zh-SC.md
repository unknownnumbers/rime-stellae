# 墨芯方案

> 本项目由人类与 AI 协作产生. 部分 AI 提出的内容可能尚未经人工审核. 若有错误或疏漏, 敬请见谅.

[English (en)](README.en.md) | [Traditional Chinese (zh-TC)](README.md) | [Simplified Chinese (zh-SC)](README.zh-SC.md)

墨芯提供中文、英文及日语输入方案, 包含墨芯前端用方案及官方 Weasel 兼容方案.

## 现有功能

- 中文全拼、缩写、既有容错、组句及本地学习, 支持 TC/SC 输出切换. 使用 `/` 固定前一个完整音节, 使用 `;` 确认其左侧整段完整拼写. 例如 `xiao/sr`、`woxiang;` 和 `wenti;s`.
- 中文草稿末尾按一次 `Tab` 回到开头. 再按一次移到已选文字末尾, 尚未选字时移到第一个音节末尾. 在已选文字和余码之间按 `Backspace` 可撤销上一次选词, 保留完整拼音. 在草稿中间补输拼音后, 按 `Tab` 会向右移过一个音节.
- 在留痕模式下, `Shift+Del` 和 `Ctrl+Del` 都只处理当前高亮中文词的这个读音. **墨芯**重置该读音的学习, 再选时从第一次算起. **官方 Weasel** 停用该条学习, 再选时恢复原次数并加一.
- 在草稿开头输入 `tT` 可暂停本次学习, 输入 `fF` 还可忽略已有学习. 按 `Ctrl+Grave` 可为后续草稿切换模式.
- 光标位于草稿末端时, 两套方案从第 8 键起以普通组句处理整段只能按单字母切分的简拼.
- 英文的完整词、补全、容错、大小写与既有缩写展开.
- 查字、Unicode 和计算工具按输入模式调用.
- 两套方案均提供平假名、片假名、汉字、romaji、q/x/v 查询模式.
- 官方 Weasel 方案使用原生整词补全, 固定直排 6 项、非内嵌.
- 默认使用通用词库. 数学、物理、电脑及诗词词汇可通过独立 DLC 安装. 数学及物理包涵盖广泛学科词汇, 诗词包收录固定来源的全量唐诗、宋诗、宋词及配套选集.

墨芯完整方案新装默认 SC 输出, 中文横排 5 项、英文直排 6 项. 两套方案保留既有学习及自定义配置的使用方式. 墨芯前端的英文模式使用蓝色 En 状态图标. 中文方案的左右 Shift 在中文与英文间切换, 红 A 保留前端的原生输入状态.

## 安装

- [墨芯前端与方案安装器](https://github.com/unknownnumbers/rime-stellae/releases).
- [官方 Weasel 方案 ZIP](https://github.com/unknownnumbers/rime-stellae/releases/latest).
- [完整方案使用说明](docs/PC.md)、[官方方案安装及合并](docs/official-weasel.md)、[DLC 来源](docs/dlc-sources.md).

共用维护源位于 [config/pc](config/pc), [config/official-weasel](config/official-weasel) 由同一源码和明确的引擎设置生成. 核对修改后执行 `python scripts/rebuild_profiles.py --refresh-source-manifest`, 再用 `--refresh-official` 及 `--check` 生成并核对派生结果. [结构说明](docs/STRUCTURE.md)介绍配置模块、Lua 分组和数据重建. 安装到已有资料夹时, 先备份同名配置并依说明合并, 保留用户词库.

2026.11.14.2 诗词 DLC 需要 2026.11.14.2 或更新的方案基座. 词表由仓库中的固定来源及构建程序生成, 可直接下载 Release 的模块 ZIP. 读音与异文采用自动处理及有限校核, 尚未逐句审校, 详见 [DLC 来源与限制](docs/dlc-sources.md).

数学、物理与电脑 DLC 随包提供英文拼写纠错索引. 已有旧包时可更新对应模块后重新部署.

## 开发与待办

[构建说明](docs/BUILD.md) | [来源及重建范围](docs/sources/README.md) | [待办](TODO.md)

原创程序与配置采用 GPL-3.0-only, 原创说明文字采用 CC BY-SA 4.0. 第三方数据及原通知保留各自授权, 见 [授权索引](THIRD_PARTY_NOTICES.md).
