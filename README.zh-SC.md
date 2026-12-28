# Rime Stellae / 墨芯

> 本项目由人类与 AI 协作产生. 部分 AI 提出的内容可能尚未经人工审核. 若有错误或疏漏, 敬请见谅.

[English (en)](README.en.md) | [Traditional Chinese (zh-TC)](README.md) | [Simplified Chinese (zh-SC)](README.zh-SC.md)

**[墨芯使用手册](docs/manual/Manual.zh-SC.md)**

墨芯提供 Windows 的 Rime 前端与配套输入方案. 前端提供 TSF 输入、候选界面、方案部署与配置管理; 方案支持中文、英文、日语及查字工具. 可选择前端与完整方案整合包, 或供官方 Weasel 使用的独立方案 ZIP. 数学、物理、电脑及诗词词汇可通过 DLC 添加.

## 安装与使用

- [墨芯 Standard](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-standard-installer.exe). 包含完整方案、三项默认字体、五个离线词库包和七款可选字体.
- [墨芯 Mini](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-mini-installer.exe). 相同的前端、完整方案和三项默认字体.
- [离线字体包](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-dlc-fonts-2026.12.29.1.zip). 供 Mini 按需加装. Standard 已自带.
- [墨芯完整方案 ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-schemes.zip), 供已安装墨芯的用户更新方案. 更新候选窗请运行安装程序.
- [官方 Weasel 0.18.0 方案 ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-official-weasel-schemes.zip), 依[安装与合并说明](schemes/docs/official-weasel.md)使用.
- 诗词 DLC 下载. [poetry_mini (经典选本与常见引句)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | [poetry_standard (历代诗词完整词库)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip)
- 支持 64-bit Windows, 并附 32-bit 应用兼容组件.
- 前端版本为 `0.17.4.61052`. 目前公开的整合包版本为 `2026.12.29.1`, 内含 `2026.12.27.1` 版方案基底.

**设置与输入**

- 在开始菜单打开 **墨芯设置中心**. 新装默认分组 `zh-HK`、简体输出和 `SC` 字形. 三项可分别修改. 选字形时, 同一组样字会随 `SC`、`TC`、`HK`、`JP`、`KR` 立即切换.
- 在 **词库扩展** 中勾选需要的词库, 点 **应用更改**. Mini 可选择本机 ZIP. 取消勾选可卸载.
- 两套方案均提高了 `墨芯` 的初始词频. 没有个人学习记录时, 输入 `moxin` 即可在第一页选到 `墨芯`.
- 32 位和 64 位应用均通过 TSF 输入. 安装时可勾选 Noto Sans CJK Regular、Noto Sans 和 Latin Modern Math. 中文横排 5 项、英文竖排 6 项. [候选窗字体说明](docs/PC.md#候選窗字體)
- 配套方案的英文模式使用蓝色 En 状态图标.
- `Ctrl+Space` 取消未上屏草稿并切换红色 A 与原有中文或英文模式. 已安装的旧版数学 DLC 可由整合安装器补齐英文拼写纠错索引.
- 中文草稿末尾按一次 `Tab` 回到开头. 再按一次移到已选文字末尾, 尚未选字时移到第一个音节末尾. 在已选文字和余码之间按 `Backspace` 可撤销上一次选词, 保留完整拼音. 在草稿中间补输拼音后, 按 `Tab` 会向右移过一个音节.
- 在留痕模式下, `Shift+Del` 和 `Ctrl+Del` 都只处理当前高亮中文词的这个读音. **墨芯**重置该读音的学习, 再选时从第一次算起. **官方 Weasel** 停用该条学习, 再选时恢复原次数并加一.
- 在草稿开头输入 `tT` 可暂停本次学习, 输入 `fF` 还可忽略已有学习. 按 `Ctrl+Grave` 可为后续草稿切换模式. [学习模式](docs/manual/Manual.zh-SC.md#learning)
- 墨芯外观自订使用 `stellae.custom.yaml`, 官方 Weasel 使用 `weasel.custom.yaml`. 安装器原样迁移墨芯旧外观文件; 若新旧文件内容不同, 先合并再升级.
- 升级保留用户自定义与学习资料. 同名自定义遮蔽方案默认时, 依[使用说明](docs/PC.md)核对与合并.

[完整方案功能](schemes/docs/PC.md) | [可选词汇与 DLC](schemes/docs/dlc-sources.md) | [构建](docs/BUILD.md) | [来源](docs/SOURCES.md) | [待办](TODO.md)

前端、完整方案及官方 Weasel 适配版源码均在本仓库维护. 共用方案来源位于 `schemes/config/pc`, 官方适配版由同一来源生成. ARM64、实体键盘及各 Windows 宿主的完整验收仍依已记录的验证范围逐项进行.

原创程序、配置、测试及资产采用 GPL-3.0-only, 原创说明文字采用 CC BY-SA 4.0. 第三方组件保留原授权及通知, 见[来源与授权](THIRD_PARTY_NOTICES.md).
