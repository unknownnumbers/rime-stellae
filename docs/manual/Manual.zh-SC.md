# 墨芯使用手册

[English (en)](Manual.en.md) | [Traditional Chinese (zh-TC)](Manual.zh-TC.md) | [Simplified Chinese (zh-SC)](Manual.zh-SC.md)

Windows 版 `2026.12.27.1`

[打出第一个词](#start) | [中文和英文](#typing) | [学习模式](#learning) | [拼音改音](#spelling) | [括号取字](#brackets) | [日语](#japanese) | [查字和计算](#tools)

[DLC 词库](#dlc) | [候选字体](#fonts) | [皮肤](#themes) | [升级和词典管理](#setup) | [常见问题](#help)

<a name="start"></a>

## 打出第一个词

1. 打开文本编辑器, 按 `Win+Space` 选 **Rime stellae**. 如果你用官方小狼毫加载墨芯方案, 请选择 **Weasel**.
2. 在中文模式输入 `nihao`. 拼音先留在草稿里, 候选框会列出 **你好**.
3. 如果 **你好** 已高亮, 按 `Space`. 也可以按词旁的数字. **你好** 这时才会写入编辑器. 输入法会记住选词习惯, 候选顺序可能有所不同.

墨芯整合安装包适用于 64 位 Windows, 也支持 32 位应用程序. 首次安装可以按下表选择安装包. [下载已公开的版本](https://github.com/unknownnumbers/rime-stellae/releases/tag/v2026.12.27.1)

| 项目 | 墨芯前端 | 官方小狼毫搭配墨芯方案 |
| --- | --- | --- |
| 安装 | Standard 包含全部离线扩展, Mini 包含基础方案和三项默认字体. | 先安装小狼毫, 再使用 `stellae-2026.12.27.1-official-weasel-schemes.zip`. [设置步骤](#setup) |
| 默认候选框 | 中文横排 5 项, 英文竖排 6 项, 日语竖排. | 各模式均为竖排 6 项. |
| 对完整中文词按括号 | 可以先看取字范围, 再加宽、移动或续拼. | `[` 立即送出高亮词的首个汉字, `]` 立即送出末个汉字. |

墨芯前端修复了 Firefox 窄输入框内长文件名横向滚动后候选窗消失的问题. 请使用整合安装器更新前端.

<a name="preferences"></a>

### 语言分组、简繁输出和候选字形

从开始菜单或托盘打开 **墨芯设置中心 > 输入偏好**. 例如, 可以在法语 (法国) 分组中使用繁体输出和 `HK` 字形. 点 **应用更改** 保存. **还原** 会放弃本页尚未应用的更改.

- **Windows 语言分组** 决定墨芯在 `Win+Space` 里出现在哪个分组. 默认是中文 (香港), 可选 Windows 中有独立语言 ID 的具体语言和区域组合.
- **默认输出** 选择简体 (SC, 默认) 或繁体 (TC). 在当前输入会话中按 `Ctrl+Shift+F` 可临时切换.
- **候选字形** 依次为 `SC` (默认)、`TC`、`HK`、`JP`、`KR`. 点选后可用同一组样字对比 Noto Sans CJK 的写法. 例如看看"返"和"花". 选择字形不会转换简繁. 文字上屏后由应用字体决定显示效果.

在安装目录打开 PowerShell 即可用命令改设置. 每个参数都可单独使用, 安装程序也接受这三项参数. 大写 `/S` 表示静默安装.

```powershell
.\StellaeSetup.exe /group:fr-FR /t /glyph:HK
.\StellaeSetup.exe /s
```

<a name="typing"></a>

## 中文和英文

中文模式输入 `moxin` 可选 **墨芯**. 输入 `moxin;` 可确认整段拼写, 缩小候选范围. 英文模式输入 `stellae` 可选 **stellae**.

| 想做什么 | 按法 |
| --- | --- |
| 切换中文和英文候选 | 在中文方案内, 单独轻按任意一侧的 `Shift`. 墨芯用蓝色 **En** 表示英文候选模式. |
| 直接输入 `/` 等符号 | 在墨芯按 `Ctrl+Space` 会清除草稿并切到红色 **A**. 再按一次会回到原来的中文或英文模式. 官方小狼毫自行处理这组快捷键. |
| 切换 SC / TC 输出 | 按 `Ctrl+Shift+F`. 全新安装默认输出 SC. |
| 移动和选词 | `Up` 或 `Down` 移动高亮位置. `Page Up` 或 `Page Down` 翻页. 数字选择当前页对应的候选. 在普通词语候选中, `,` 和 `.` 分别移到上一项和下一项. |
| 修改中文草稿 | 在末尾按 `Tab` 回到开头. 再按一次跳到已选文字之后, 还没选字时跳到第一个音节之后. `Shift+Tab` 往回跳. |

输入编码时, `Ctrl+A` 和 `Ctrl+D` 相当于 `Left` 和 `Right`, `Ctrl+G` 相当于 `Backspace`. 有候选时, 用 `Ctrl+W` 翻到上一页, 用 `Ctrl+S` 翻到下一页. 在一般的中英文词语列表里, `=` 同样可以翻到下一页. `-` 则先输入连字符, 等当前草稿翻到过后面的页面, 才改为翻回上一页. 不妨输入 `shi`, 先按 `=` 再按 `-` 试试.

**拼音.** 可以输入全拼或简拼. 新装时优先显示全拼吻合的候选. 例如输入 `she`, 首页就能看到 **射**. 在 SC 下常选 **适合**, 它也能排到前面. 一串字母有多种读法时, 可以在需要的位置加上标记.

| 标记 | 试一试 | 作用 |
| --- | --- | --- |
| `'` | `xi'an` 可选 **西安**. | 指明两个音节从哪里分开. |
| `/` | `xian/ren` 可选 **先人**. | 锁定前一个完整音节 `xian` 及其边界. |
| `;` | `wenti;s` 根据输出字形可选 **问题是** 或 **問題是**. | 要求左边的 `wenti` 全拼匹配. 后面的 `s` 仍可用简拼. |

同一个边界可以加上不同标记. 输入 `hao;;` 时, 草稿停在 `hao;`. 按一次 `Backspace` 就撤回一个标记. 打开 `Caps Lock` 时, 在待选的大写拼音后按 `/` 或 `;`, 会转为小写并加上标记. 如果要在词后打出斜线, 先选词上屏, 再切到墨芯的红色 **A** 输入斜线.

在中文草稿 `xiao/` 按 `Enter`, 可以把含标记的原码 `xiao/` 直接送出. 打开 `Caps Lock` 后仍可以用 `Tab` 移动和用 `Backspace` 修改草稿.

用 `ben`、`pen`、`men`、`fen` 输入本、盆、门、分, 用 `bong`、`pong`、`mong`、`fong` 输入崩、碰、梦、风. `feng` 按 `fen g` 切分. 疼用 `ten`, 痛用 `tong`.

两套方案为 8,519 个词指定整词读音. 初次使用时, `hangye` 首选行业, `xinye` 首选兴业. 用 `xinye` 仍可选取和学习行业. `minchao` 和 `minzhao` 都可输入明朝.

**简拼、纠错和分段选词.** `ken` 可以选到 **可能**. 想打 **不好** 时, 即使多打了一个 `u` 变成 `buuhao`, 仍可以在候选中找到这个词.

试打 `womenzaikaolv`, 先选 **我们在**. 这时文字还没上屏, `kaolv` 仍留在草稿里. 再选 **考虑**, 整句 **我们在考虑** 才会出现在编辑器里. 需要时可以翻页找词.

在草稿末尾按 `Backspace` 会删除最后一个字母. 按两次 `Tab` 移到已选文字和余码之间, 再按 `Backspace` 就能撤销上一次选词, 拼音完整保留. 只想送出已选文字时, 按 `Esc` 取消余码, 再按 `Enter` 上屏.

在草稿中间补输拼音后, 按 `Tab` 会向右移过一个音节. 例如 `好的jin|shijie` 会变成 `好的jinshi|jie`. 竖线表示光标位置.

**英文.** 在英文候选模式, `hepl` 可选 **help**, `WH` 可选 **WHERE**, `btw` 可展开为 **by the way**. 在词尾按 `Space` 会送出高亮词并加上一个空格. 用候选数字可以只送出该词. 按 `Enter` 则照原样送出字母, 例如保留 `wheer` 的拼写.

英文单词可以带撇号或连字符, 所以 `don't` 和 `well-being` 会作为完整的词输入. 输入中文时按普通的 `"`, 会打出标点符号.

SC 输出下, 输入 `kunjiao` 可以选 **困觉** 或 **睏觉**. 两种写法分别学习. 在同一段草稿里先选 **睏** 再选 **觉**, 也会记到 **睏觉**.

<a name="learning"></a>

## 学习模式

按 `Ctrl+Grave` 打开菜单. 如果选项收在同一行, 先选该行展开. 中文和英文菜单的第 4 项开关计算器, 第 5 项循环切换学习模式. 日语菜单的第 2 项可切换同一模式.

| 当前模式 | 使用已有学习 | 写入新学习 | 再选一次 |
| --- | --- | --- | --- |
| 留痕 | 是 | 是 | 匿名 |
| 匿名 | 是 | 否 | 忘却 |
| 忘却 | 否 | 否 | 留痕 |

只想改变本次输入时, 在草稿开头输入 `tT` 使用匿名模式, 或输入 `fF` 使用忘却模式. 例如 `tTnihao` 沿用平时的排序, `fFnihao` 使用基础词库与已启用的词汇包. 先选一部分后, 余码仍受保护, 直到整份草稿上屏或取消.

同一前端的不同窗口和语言共用菜单状态, 两套前端分别保存. 提高保护立即生效, 降低保护从下一份草稿开始. 留痕时草稿没有额外的模式提示. 这些模式只影响输入法的学习, 上屏文字仍会交给当前应用.

<a name="spelling"></a>

## 拼音改音

输入中文拼音时, 墨芯一律把 `ing` 切成 `in` + `g`, 把 `eng` 切成 `en` + `g`. 平时拼作 -ing 或 -eng 的音节, 请打 -in 或 -en. 这两种拼写里的 `g` 会归到下一段, 可以当下一段的声母. 这只影响打法, 词典读音仍是国语.

| 词 | 输入 | 切分 |
|---|---|---|
| 平 | `pin;` | `pin` |
| 风 | `fen;` | `fen` |
| 苹果 | `pinguo` | `pin` + `guo` |
| 风格 | `fenge` | `fen` + `ge` |
| 东 | `dong;` | `dong` |

- `ang`、`ong` 照旧保留 `g`, 例如 `dong;`.
- 想自己标出分界, 可以输入 `pin/guo` 或 `fen/ge`.
- 表中的拼写请连续输入. 加号表示两个音节在哪里分开.
- 末尾的 `;` 要求左边是完整拼写, 可以包含好几个音节. `pin;`、`fen;` 只是特意测试单个音节.

在墨芯或官方小狼毫试打 `pinguo`. 第一次按 `Tab` 回到开头, 第二次停在 `pin` 后面.

日语模式用拼音查汉字时, `vmin` 可选 **明**, `vfen` 可选 **風**. 普通日语罗马字和英文仍按原来的拼法.

**快速检查.** `pin;` 可选 **平**, `fen;` 可选 **风**. 在 `ping;` 或 `feng;` 多打一个 `g`, 就无法用这个全拼选到该字. 单打 `ping` 时, 候选还可能包含英文单词和补全词.

<a name="brackets"></a>

## 在墨芯取字后接着拼

输入 `haode[`. 括号仍在草稿里, 候选框也保留 **好的** 等完整词. 每一行的首字是当前取出的部分, 内置主题会把其余字显示为灰色, 比如这里的 **的**. 其他主题可以自定义这个颜色. 按 `Space` 送出高亮行所取的字, 按候选数字则送出该行所取的字.

如果想接着拼, 直接输入 `ba`. 在 `haode[ba` 这个草稿里, **好吧**、**高吧**、**搞吧** 都可能出现. 到这一步才选你要的结果.

如果高亮的词只对应草稿前段的拼音, 按 `[` 可预览它的首字. 按 `Space` 确认后, 剩余拼音仍在草稿里, 可以接着选词.

输入 `jintianxiayu`, 看 **今天下雨** 这一行的变化.

| 拼音后的括号 | 取出的部分 | 按键的作用 |
| --- | --- | --- |
| `[` | 今 | 从首字起取. |
| `[[` | 今天 | 再按起始方向的括号, 范围加宽一字. |
| `[[]` | 天下 | 按另一个括号, 整段平移一字. |
| `[[]]` 或 `[[]]]` | 下雨 | 各行到自己的词尾即停. |
| `]]` | 下雨 | 从词尾起取两字. |
| `]]]` | 天下雨 | 再按一次右括号, 从词尾起取三个字. |

拼写标记可以和括号放在同一个边界. 例如输入 `haode[;]`, `;` 核对全拼, `[]` 移到第二个字. 选 **好的** 这一行会送出 **的**.

`Backspace` 撤回最后一个括号. 在 `haode[]ba` 按 `Tab`, 依次停在 `hao|de[]ba`、`haode[]|ba`、`haode[]ba|`. 这里的 `|` 表示光标. 每份中文或日语草稿最多容纳 20 个括号, 和默认的 48 个待选拼写字母分开计数.

<a name="japanese"></a>

## 日语

按 `Ctrl+E` 进入日语, 按 `Ctrl+R` 回到中文方案.

| 输入 | 候选或结果 |
| --- | --- |
| `kana` 或 `KANA` | **かな** 或 **カナ**. 小写输入平假名, 大写输入片假名. |
| `xa` 或 `xXaA` | **ぁ** 或 **ぁァ**. 用 `xX` 可以连续输入一串小假名. |
| `qnihon` 或 `qQTaBeRu` | **日本** 或 **食べる**. `q` 用日语读音查词, `qQ` 让后续拼写都留在查词模式. |
| `vshan` | 用中文拼音找到 **山**. 高亮后, `Shift+Enter` 送出音读 `山 (さん)`, `Ctrl+Enter` 送出训读 `山 (やま)`. |
| `kuten` 或 `touten` | 按名称选日语句号 (U+3002) 或顿号 `、`. |

另起日语草稿, 输入 `kagikakko` 可以选直角引号的前引号 (U+300C) 或后引号 (U+300D). 输入 `dasshu` 可以选一条或两条横线 (U+2015).

较长的拼音查询可以用 `vV` 开头. 结尾加小写 `v` 查逐字读音, 加大写 `V` 查整词读音. 在单字 `v` 查询中, `Ctrl+Shift+Enter` 可以连同候选注释送出. 在墨芯按 `Shift+1`, 会对第 1 行执行 `Shift+Enter`. 按 `Ctrl+1` 则对同一行执行 `Ctrl+Enter`. 换成当前页其他行的数字即可指定该行.

**在墨芯逐段打出 食べ物.** 打开一个空白编辑器, 就能看清楚哪一步才上屏.

| 操作 | 候选框的变化 | 写入编辑器的文字 |
| --- | --- | --- |
| 输入 `vshi'be'vwu`. | 共三段. `vshi` 和 `vwu` 用中文拼音查汉字, `be` 用日语罗马字. | 尚未写入. |
| 按 `Tab`, 找到 **食** 后按它的候选数字, 需要时可以翻页. | 已选 **食**, 剩余 `be'vwu`. | 尚未写入. |
| 按 `Tab`, 再按 `Space` 选 **べ**. | 已选 **食べ**, 剩余 `vwu`. | 尚未写入. |
| 按 `Tab`, 用候选数字选 **物**. | 草稿结束. | **食べ物** |

新的一段要用拼音, 需要再加 `v`. 在 `vxi'an` 选 **西** 可得到 **西あん**. 在 `vxi'van` 选 **西** 和 **安** 可得到 **西安**. 在墨芯的日语方案取字时, 另起草稿输入 `qtabemono`, 看 **食べ物** 这一行. 在原拼写后加 `[]` 会取 **物**, 加 `[[` 则取 **食べ物**, 两个汉字之间的假名也会保留.

两种前端都可以输入整词查询 `vVyinhuaV`, 高亮 **映画** 后按 `Shift+Enter` 或 `Ctrl+Enter`, 插入 `映画 (えいが)`. 原生 Stellae 还可以用方括号只查词的一部分. 输入 `qtabemono[]`, 高亮 **食べ物** 后按 `Ctrl+Enter` 得到 `物 (もの)`, 按 `Shift+Enter` 则查询取字范围的音读.

在 `vV` 查询中添加或删除末尾的 `v` 或 `V`, 会在当前行切换读音显示. 在 `v`、`vV`、`q`、`qQ` 查询中移动光标也会保留当前页和高亮候选.

<a name="tools"></a>

## 查字、输入符号和计算

在中文模式另起草稿. 工具前缀区分大小写.

| 输入 | 如何使用 |
| --- | --- |
| `uUmuwei` | 按部件查字. `mu` 和 `wei` 可以找到 **梶**, 需要时可以翻页. 在 `uU` 后也可以用笔画码, `h` 为横、`s` 为竖、`p` 为撇、`n` 为捺、`z` 为折. 末尾加 `U` 可以看已收录的读音. |
| `U68B6` | 用十六进制 Unicode 码位直接找 **梶**. 按 `Space` 送出高亮字符, 按 `Ctrl+Enter` 可以附上码位. |
| `cC8/2` | 候选有 `8/2=4` 和 `4`. 用方向键选择, 再按 `Space` 送出. |
| `alpha`、`pi`、`partial` 或 `juhao` | 按名称找 **α**、**π**、**∂** 或中文句号 (U+3002). 名称也是拼音时, 符号可能在后面的候选页. |

**反查.** 输入 `uUmumu` 并高亮 **林**, 按 `Ctrl+Enter` 会插入带笔顺的 `林 (hspnhspn)`. 另起草稿输入 `uUmumuU`, 再高亮 **林**, 同一个键会插入 `林 (lin2)`, 按 `Space` 则只插入 **林**. 这里的声调标法与常见写法不同, 一声为 `1`, 二声为 `2`, 三声写作 `3/4`, 四声写作 `5/6`, `v` 代表 ü, 如 `nv3/4`. 有些字会列出多个读音.

输入 `uUyiba`, 翻页高亮 **袚** 后加 `U`, 原位置会显示 `bo1 / fu2`. 把光标移到 `uUyiba|U` 仍可查看读音. 删除末尾的 `U` 会恢复拆字提示, 页码和高亮都保留.

**Unicode.** 输入大写 `U`, 后接 2 到 6 位十六进制数字, `A`-`F` 大小写均可. 继续输入数字会延长编码. 像 `U68B` 这样较短的编码, 也可能列出多一位数字的字符, 其中包括 `梶 (U+68B6)`. 输入 `U68B6` 并高亮 **梶** 后, 按 `Space` 插入 **梶**, 按 `Ctrl+Enter` 插入 `梶 (U+68B6)`, 按 `Enter` 则原样插入 `U68B6`.

**计算器.** 以 `cC` 开头就能使用内置计算器, 无需安装数学词汇 DLC. 它支持四则运算、`^`、括号、阶乘 (`!`)、平方根 `sqrt`、弧度制三角函数 (可用 `pi`)、`gcd`、组合数, 以及常用对数 `log(x)`、自然对数 `ln(x)` 和指定底数的 `log(base,x)`. 例如 `cC5!` 得到 120, `cCsin(pi/2)` 得到 1, `cCcomb(5,2)` 得到 10.

开启 `算 on` 后, 在中文模式用数字或运算符号开始草稿即可计算. 字母开头仍可正常打字. 手动输入 `cC` 时, 第一个算式字符会取代前缀. 在 `cC1` 按一次 `Backspace` 会回到 `cC`, 再按一次才退出. 也可组合使用前缀, 例如 `tTcC8/2`.

输入的数字会接在算式后面. 用方向键选择算式或结果, 再按 `Space` 或 `Enter` 上屏. 算式不完整时, 比如 `cC8+`, 按 `Space` 可以继续输入, 按 `Enter` 则会把算式连同错误提示一起上屏.

<a name="dlc"></a>

## 词库扩展包 (DLC)

四个词库都支持本版, 可以按需安装. 诗词提供两种容量.

| 扩展包 | 内容 | 试打 | 结果 |
|---|---|---|---|
| [`math`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-math-2026.12.08.2.zip) | 数学词汇, 附英文拼写纠错索引 | `tezhenzhi` | 特征值 (eigenvalue) |
| [`physics`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-physics-2026.12.08.2.zip) | 物理词汇, 附英文拼写纠错索引 | `guangsu` | 光速 (speed of light) |
| [`computer`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-computer-2026.12.08.2.zip) | 计算机词汇, 附英文拼写纠错索引 | `luyouqi` | 路由器 (router) |
| [`poetry_mini`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | 经典选本与常见引句 | `chuangqianminyueguang` | 床前明月光 |
| [`poetry_standard`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip) | 历代诗词完整词库 | `chuangqianminyueguang` | 床前明月光 |

**墨芯设置中心 > 词库扩展**

1. Standard 已附五个 ZIP, 可以在安装时或设置中心直接勾选. Mini 可点 **选择 ZIP** 打开本地词库包.
2. 勾选需要的词库. 诗词 Mini 和标准版共用 `stellae_dlc/poetry`, 只能勾选一种. 切换时可以对比版号和词条数.
3. 点 **应用更改**. 更新时选 **更新...** 并指定本地文件. 卸载时取消勾选. 确认清单后, 墨芯会一次部署所选更改.

遇到个人改动, 设置中心会保留原文件. 部署失败时会尝试恢复原词库并重新部署. **个人词典** 管理学习记录, 可单独导入、导出或恢复快照.

要确认装了哪一版, 打开该目录下的 `manifest.tsv`. Mini 的 `revision` 以 `-mini` 结尾, 标准版只写版号. `cn-rows` 是词条数.

`tezhenzhi` 和 `chuangqianminyueguang` 都按 -in/-en 打法, **征** 打 `zhen`, **明** 打 `min`. 有些词也可能来自基础词库或你学过的词, 所以打得出来不代表扩展包已经生效, 请核对文件位置, 并在该前端完成重新部署.

**手动安装 (适用于两种前端)**

1. 打开当前所用前端的用户文件夹. 使用墨芯时, 可在开始菜单的墨芯组里选 **用户文件夹**. 把每个 ZIP 解压到这里, 保留模块中的文件结构.
2. 确认词典路径正好是 `stellae_dlc/<pack>/words.dict.yaml`, 例如 `stellae_dlc/math/words.dict.yaml` 或 `stellae_dlc/poetry/words.dict.yaml`.
3. 在同一个前端重新部署. 使用墨芯时, 在开始菜单的墨芯组里选 **重新部署**. 使用官方小狼毫时, 运行小狼毫自己的重新部署命令.

原生 Stellae 和官方小狼毫都在用的话, 要在每个需要扩展包的配置里分别安装, 再重新部署.

**更新或卸载**

- 更新时, 只替换该模块的整个文件夹, 例如 `stellae_dlc/poetry`, 再重新部署.
- 卸载时, 只删除该文件夹, 再重新部署. 你学过的词仍可能出现.

<a name="fonts"></a>

## 候选字体

1. 打开 **墨芯设置中心 > 外观与字体 > 字体与配色**.
2. 分别为 **候选字**、**序号** 和 **注释** 选择字体和字号. 可以用内置的 Noto Sans CJK 系列, 也可以选 Windows 已安装的其他字体.
3. 对照中文横排和日文竖排的实时预览. 选 **跟随候选字** 可以让序号或注释沿用候选字体. 注释字号选 **自动** 时, 中文用 12 pt, 英文用 14 pt. 选定具体字号后, 切换模式会保留该字号.
4. 点 **确定** 应用更改. 点 **撤销本次更改** 可继续试选, 点 **取消** 则退出.

在 **墨芯设置中心 > 外观与字体 > 分组字体** 中, 分别为拉丁字母、希腊字母和公式符号选择系统字体. 用 **添加字体** 增加后备字体, 用上下箭头调整顺序. 每个字符从上往下找, 都找不到或列表为空时沿用原候选字体. 默认用 Latin Modern Roman 10 显示拉丁字母, 用 Latin Modern Math 显示希腊字母和公式符号. 可对照预览中的 `φ` 和 `ϕ`, 再点 **应用字体**. 字体只影响显示, 不改变上屏的字符和中日韩字形设置.

在 **外观与字体 > 字体管理** 中, 勾选要为当前 Windows 用户安装的字体. Standard 附思源黑体 SC、思源宋体 SC、Noto Sans、Inconsolata、更纱等距 SC 和霞鹜文楷 GB, 六项默认都不勾选. Mini 可点 **打开字体包** 选择 `stellae-dlc-fonts-VERSION.zip`, 也可将它放在同版安装包旁边.

**已安装** 表示由墨芯安装, **已安装 (Windows)** 表示通过其他方式安装. 要从当前账户卸载字体, 取消勾选后点 **应用更改**, 核对列出的样式再确认. 卸载会影响使用这些字体的其他应用. 如果状态带有链接, 可点击进入 Windows 字体设置.

要改用墨芯提供的字体, 等状态变成 **可安装** 后重新勾选, 再点 **应用更改**. 墨芯只能装回包内的样式. Latin Modern Roman 10 只含 Regular.

![同一组样字在默认、SC、TC 和 HK 候选字体下的对照](../../schemes/config/pc/preview/candidate_font.png)

- 字体决定候选字的样子. 要切换 SC / TC 输出, 请按 `Ctrl+Shift+F`.
- 只换字体时, 候选框会刷新, 打到一半的内容会保留. 升级后也会保留你选的字体.
- 在 Windows 10 1607 及以上版本, 安装包默认勾选三项字体, 离线装到当前 Windows 用户的字体库. Noto Sans CJK Regular 提供五种候选字形, Latin Modern Roman 10 用于拉丁字母, Latin Modern Math 用于希腊字母和公式符号. 每组默认只有一个首选字体. 取消勾选会跳过安装, 已有字体仍可在其他应用中使用. 升级时沿用上次选择.
- 如果生僻字显示为方框, 可以在 Windows 另外安装后备字体 `Jigmo2.ttf` 和 `Jigmo3.ttf`. [下载 Jigmo 字体](https://kamichikoichi.github.io/jigmo/)

原生墨芯在 **输入偏好** 中选择字形. 如果已在 **外观与字体 > 字体与配色** 中单独指定字体, 对应的候选字、序号或注释优先使用个人设置. 在官方小狼毫中, 如果只想更换候选文字的字体, 请在 `weasel.custom.yaml` 现有的 `patch:` 下添加 `"style/font_face": "Noto Sans CJK HK"`, 保留其他条目并重新部署. 该字体需要事先安装.

墨芯将个人设置写入 `stellae.custom.yaml`. 小狼毫使用 `weasel.custom.yaml`. 两边通用的字体字段是 `style/font_face`、`style/label_font_face`、`style/comment_font_face`, 对应字号字段把 `_face` 换成 `_point`.

<a name="themes"></a>

## 候选框皮肤

在 **墨芯设置中心 > 外观与字体** 选择主题, 查看配色后点 **应用主题**. 夜航以深蓝色为底, 墨白则用黑色标出浅色背景上的当前候选.

打开 **字体与配色**. 选好皮肤后, 点 **背景**、**候选字**、**高亮字** 或 **注释** 调色. 两个样例会立即更新. 调色只改选中的皮肤, 原有透明度保留.

| 墨芯 / Rime Stellae (`reference_gray`) | 櫻粉 / Sakura (`stellae_sakura`) |
| --- | --- |
| ![灰底, 暖色标示当前候选](../../schemes/config/pc/preview/color_scheme_reference_gray.png) | ![淡粉色背景](../../schemes/config/pc/preview/color_scheme_stellae_sakura.png) |

| 霧紫 / Lavender (`stellae_lavender`) | 夜航 / Night (`stellae_night`) |
| --- | --- |
| ![淡紫色背景](../../schemes/config/pc/preview/color_scheme_stellae_lavender.png) | ![深蓝色背景](../../schemes/config/pc/preview/color_scheme_stellae_night.png) |

| 絳星 / Crimson (`stellae_crimson`) | 墨白 / Mono (`stellae_mono`) |
| --- | --- |
| ![深色背景, 绛红色选中区](../../schemes/config/pc/preview/color_scheme_stellae_crimson.png) | ![浅色背景, 黑色选中区](../../schemes/config/pc/preview/color_scheme_stellae_mono.png) |

在默认皮肤 (`reference_gray`) 下输入 `haode[`. 在 **好的** 这一行, **好** 保留原来的字色, **的** 变成灰色, 因为它在选中范围之外.

想让这个灰色深一点, 把下面缩进的那一行加进 `stellae.custom.yaml` 现有的 `patch:` 块, 保留原有条目, 再重新部署.

```yaml
patch:
  "preset_color_schemes/reference_gray/bracket_inactive_text_color": 0xff808080
```

这样会把范围外的文字从 `0xffb3b3b3` 调深为 `0xff808080`. 色码使用 `0xAABBGGRR` 格式. 如果想在浅色模式用 Sakura、深色模式用 Night, 把下面两行加入已有的 `patch:` 块, 再重新部署.

```yaml
  "style/color_scheme": stellae_sakura
  "style/color_scheme_dark": stellae_night
```

官方小狼毫的 Stellae 配置同样带有这六套命名主题. 若想浅色模式用 Sakura, 深色模式用 Night, 请在 `weasel.custom.yaml` 的 `patch:` 下加入与示例相同的 `style/color_scheme` 和 `style/color_scheme_dark` 条目, 然后重新部署. 逐字方括号颜色仅原生 Stellae 支持.

<a name="setup"></a>

## 升级和词典管理

升级原生 Stellae 时, 运行与所用版本对应的集成安装程序. 已学习的词语、原来的候选字体和自定义设置都会保留. 建议先备份用户文件夹, 并合并安装程序提示冲突的自定义文件. 仅含方案的 ZIP 也可以刷新现有的原生安装. 方括号预览需要对应的前端, 两个前端请分别使用各自的用户文件夹. 本版墨芯的方案压缩包是 `stellae-2026.12.27.1-schemes.zip`.

**首次在小狼毫使用墨芯.** 安装官方小狼毫 0.18.0 后, 打开 `stellae-2026.12.27.1-official-weasel-schemes.zip`, 将 `FreshUserProfile/` 中的内容复制到空的用户文件夹. 重新部署一次, 默认进入 **墨芯基底** (`cn_stellae`). 输入 `nihao`, 首选应为 **你好**.

**更新已有的小狼毫.** 先备份用户文件夹, 保留已学习的词典, 然后用 `payload/` 中的文件更新. 从 `samples/` 里的 `weasel.custom.yaml`、`default.custom.yaml` 和 `rime.lua` 合并需要的条目, 再重新部署. 如果配置非常旧, 请参照 `tools/upgrade/` 中的离线迁移说明. [小狼毫安装与迁移](https://github.com/unknownnumbers/rime-stellae/blob/v2026.12.27.1/schemes/docs/official-weasel.md)

**用户词典管理.** 在原生 Stellae 中, 从开始菜单打开用户词典管理, 选择要处理的词典, 中文选 `cn_stellae`, 英文选 `en_intelligence`, 日文汉字选 `jp_kanji`. 可以用备份功能保存词典快照, 也可以导出或导入词语列表.

要用命令管理词典, 在安装目录打开 PowerShell. 备份命令会输出快照路径. 导出和导入使用制表符分隔的词条文件. 示例中的文件名可以替换.

```powershell
.\StellaeDeployer.exe /dict list
$snapshot = .\StellaeDeployer.exe /dict backup cn_stellae
.\StellaeDeployer.exe /dict export cn_stellae ".\words.txt"
.\StellaeDeployer.exe /dict import cn_stellae ".\new-words.txt"
.\StellaeDeployer.exe /dict restore "$snapshot"
```

按需单独执行这些命令. 恢复和导入会合并到当前词典. 单独使用 `/dict` 可打开图形界面.

在留痕模式下, `Shift+Del` 和 `Ctrl+Del` 都只处理当前高亮中文词的这个读音. **墨芯**重置该读音的学习, 再选时从第一次算起. **官方 Weasel** 停用该条学习, 再选时恢复原次数并加一. 例如删除 `minchao` 下的明朝学习记录, `minzhao` 下的记录会保留. 基础词典仍提供明朝.

开始菜单的墨芯组里还有 **用户资料同步**.

<a name="help"></a>

## 常见问题

**只能打出英文字母.** 在文本编辑器按 `Win+Space` 选对输入法. 墨芯显示红色 **A** 时, 按 `Ctrl+Space` 返回. 如果显示蓝色 **En**, 轻按一次 `Shift`. 再输入 `nihao` 检查候选是否有 **你好**. 小狼毫请选择中文方案, 并确认已切到中文模式.

**重启后找不到方案.** 从出问题的前端打开用户文件夹, 检查该方案和词典文件是否在这里. 如果有缺漏, 合并或重新安装对应的方案包, 重新部署, 再选 `cn_stellae` 测试 `nihao`. 如果两个前端都在用, 请分别检查各自的用户文件夹.

**一按括号就送出一个字.** 在官方小狼毫, 对完整词按括号就会取出首字或末字. 如果想先看整词并接着拼, 请在 `Win+Space` 选 **Rime stellae**. 如果旧版墨芯也有这个现象, 请用此版本的整合安装器更新.

**长草稿输不进更多字符.** 默认上限按尚未选定的部分计算. 中文和日语各为 48 个拼写字母, 英文和 `uU` 查字各为 64 个字符, `cC` 算式为 256 个字符, `U` 后可以输入 6 位十六进制数. 达到上限仍可以修改草稿或选词. 墨芯的中日文括号单独计数, 每份草稿最多 20 个.

> 本项目由人类与 AI 协作产生. 部分 AI 提出的内容可能尚未经人工审核. 若有错误或疏漏, 敬请见谅.
