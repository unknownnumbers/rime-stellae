# 墨芯使用手冊

[English (en)](Manual.en.md) | [Traditional Chinese (zh-TC)](Manual.zh-TC.md) | [Simplified Chinese (zh-SC)](Manual.zh-SC.md)

Windows 版 `2026.12.27.1`

[打出第一個詞](#start) | [中文和英文](#typing) | [學習模式](#learning) | [拼音改音](#spelling) | [括號取字](#brackets) | [日語](#japanese) | [查字和計算](#tools)

[DLC 詞庫](#dlc) | [候選字型](#fonts) | [皮膚](#themes) | [升級和詞典管理](#setup) | [疑難排解](#help)

<a name="start"></a>

## 打出第一個詞

1. 開啟文字編輯器, 按 `Win+Space` 選 **Rime stellae**. 如果你用官方小狼毫載入墨芯方案, 請選 **Weasel**.
2. 在中文模式輸入 `nihao`. 拼音先留在草稿, 候選窗會列出 **你好**.
3. 如果 **你好** 已反白, 按 `Space`. 也可以按詞旁的數字. **你好** 這時才會寫入編輯器. 輸入法會記住選詞習慣, 候選次序可能有所不同.

墨芯整合安裝器適用於 64 位元 Windows, 亦支援 32 位元應用程式. 首次安裝可按下表選擇套件. [下載已公開的版本](https://github.com/unknownnumbers/rime-stellae/releases/tag/v2026.12.27.1)

| 項目 | 墨芯前端 | 官方小狼毫搭配墨芯方案 |
| --- | --- | --- |
| 安裝 | Standard 包含全部離線擴充, Mini 包含基礎方案和三項預設字型. | 先安裝小狼毫, 再使用 `stellae-2026.12.27.1-official-weasel-schemes.zip`. [設定步驟](#setup) |
| 預設候選窗 | 中文橫排 5 項, 英文直排 6 項, 日語直排. | 各模式均為直排 6 項. |
| 對完整中文詞按括號 | 可先看取字範圍, 再加寬、移動或續拼. | `[` 立即送出反白詞的首個漢字, `]` 立即送出末個漢字. |

墨芯前端修復了 Firefox 窄輸入框內長檔名橫向捲動後候選窗消失的問題. 請使用整合安裝器更新前端.

<a name="preferences"></a>

### 語言分組、簡繁輸出和候選字形

從開始功能表或系統匣開啟 **墨芯設定中心 > 輸入偏好**. 例如, 可以在法語 (法國) 分組中使用繁體輸出和 `HK` 字形. 按 **套用變更** 儲存. **還原** 會放棄本頁尚未套用的變更.

- **Windows 語言分組** 決定墨芯在 `Win+Space` 裡出現在哪個分組. 預設是中文 (香港), 可選 Windows 中有獨立語言 ID 的具體語言和地區組合.
- **預設輸出** 選擇簡體 (SC, 預設) 或繁體 (TC). 在目前的輸入工作階段按 `Ctrl+Shift+F` 可暫時切換.
- **候選字形** 依序為 `SC` (預設)、`TC`、`HK`、`JP`、`KR`. 點選後可用同一組樣字對照 Noto Sans CJK 的寫法. 例如看看"返"和"花". 選擇字形不會轉換簡繁. 文字送出後由應用程式的字型決定顯示效果.

在安裝目錄開啟 PowerShell 即可用命令更改設定. 每個參數均可單獨使用, 安裝程式也接受這三項參數. 大寫 `/S` 表示無訊息安裝.

```powershell
.\StellaeSetup.exe /group:fr-FR /t /glyph:HK
.\StellaeSetup.exe /s
```

<a name="typing"></a>

## 中文和英文

中文模式輸入 `moxin` 可選 **墨芯**. 輸入 `moxin;` 可確認整段拼寫, 縮小候選範圍. 英文模式輸入 `stellae` 可選 **stellae**.

| 想做甚麼 | 按法 |
| --- | --- |
| 切換中文和英文候選 | 在中文方案內, 單獨輕按任一邊的 `Shift`. 墨芯以藍色 **En** 表示英文候選模式. |
| 直接輸入 `/` 等符號 | 在墨芯按 `Ctrl+Space` 會清除草稿並切到紅色 **A**. 再按一次會回到原來的中文或英文模式. 官方小狼毫自行處理這組快捷鍵. |
| 切換 SC / TC 輸出 | 按 `Ctrl+Shift+F`. 全新安裝預設輸出 SC. |
| 移動和選詞 | `Up` 或 `Down` 移動反白位置. `Page Up` 或 `Page Down` 翻頁. 數字選取當頁對應的候選. 在普通詞語候選中, `,` 和 `.` 分別移到上一項和下一項. |
| 修改中文草稿 | 在末尾按 `Tab` 回到開頭. 再按一次跳到已選文字之後, 還未選字時跳到第一個音節之後. `Shift+Tab` 往回跳. |

組字時, `Ctrl+A` 和 `Ctrl+D` 的作用如同 `Left` 和 `Right`, `Ctrl+G` 則等同 `Backspace`. 出現候選時, `Ctrl+W` 翻到上一頁, `Ctrl+S` 翻到下一頁. 在一般的中英文詞語清單中, `=` 也能翻到下一頁, `-` 則會先輸入連字號, 等這份草稿翻過後面的頁面, 才改為翻回上一頁. 可以輸入 `shi`, 按 `=` 再按 `-` 試試看.

**拼音.** 可以輸入全拼或簡拼. 新裝時優先顯示全拼吻合的候選. 例如輸入 `she`, 首頁就能看到 **射**. 在 TC 下常選 **適合**, 它也能排到前面. 一串字母有多種讀法時, 可在需要的位置加上標記.

| 標記 | 試一試 | 作用 |
| --- | --- | --- |
| `'` | `xi'an` 可選 **西安**. | 指明兩個音節從哪裏分開. |
| `/` | `xian/ren` 可選 **先人**. | 鎖定前一個完整音節 `xian` 及其邊界. |
| `;` | `wenti;s` 按輸出字形可選 **问题是** 或 **問題是**. | 要求左邊的 `wenti` 全拼吻合. 後面的 `s` 仍可用簡拼. |

同一個邊界可以加上不同標記. 輸入 `hao;;` 時, 草稿停在 `hao;`. 按一次 `Backspace` 就撤回一個標記. 開啟 `Caps Lock` 時, 在待選的大寫拼音後按 `/` 或 `;`, 會轉為小寫並加上標記. 若要在詞後打出斜線, 先選詞上屏, 再切到墨芯的紅色 **A** 輸入斜線.

在中文草稿 `xiao/` 按 `Enter`, 可把含標記的原碼 `xiao/` 直接送出. 開啟 `Caps Lock` 後仍可用 `Tab` 移動和用 `Backspace` 修改草稿.

用 `ben`、`pen`、`men`、`fen` 輸入本、盆、門、分, 用 `bong`、`pong`、`mong`、`fong` 輸入崩、碰、夢、風. `feng` 按 `fen g` 切分. 疼用 `ten`, 痛用 `tong`.

兩套方案為 8,519 個詞指定整詞讀音. 初次使用時, `hangye` 首選行業, `xinye` 首選興業. 用 `xinye` 仍可選取和學習行業. `minchao` 和 `minzhao` 都可輸入明朝.

**簡拼、糾錯和分段選詞.** `ken` 可選 **可能**. 想打 **不好** 時, 即使多打一個 `u` 成了 `buuhao`, 仍可在候選中找到這個詞.

試打 `womenzaikaolv`, 先選 **我們在**. 此時文字還未上屏, `kaolv` 仍留在草稿裏. 再選 **考慮**, 整句 **我們在考慮** 才會送到編輯器. 需要時可翻頁找詞.

在草稿末尾按 `Backspace` 會刪除最後一個字母. 按兩次 `Tab` 移到已選文字與餘碼之間, 再按 `Backspace` 就能撤銷上一次選詞, 拼音完整保留. 只想送出已選文字時, 按 `Esc` 取消餘碼, 再按 `Enter` 上屏.

在草稿中間補輸拼音後, 按 `Tab` 會向右移過一個音節. 例如 `好的jin|shijie` 會變成 `好的jinshi|jie`. 豎線表示游標位置.

**英文.** 在英文候選模式, `hepl` 可選 **help**, `WH` 可選 **WHERE**, `btw` 可展開為 **by the way**. 在詞尾按 `Space` 會送出反白詞並加上一個空格. 用候選數字可只送出該詞. 按 `Enter` 則照原樣送出字母, 例如保留 `wheer` 的拼寫.

英文單字可保留撇號或連字號, 因此 `don't` 和 `well-being` 都能完整輸入. 在中文輸入時鍵入一般的 `"`, 會得到標點符號.

SC 輸出下, 輸入 `kunjiao` 可以選 **困觉** 或 **睏觉**. 兩種寫法分別學習. 在同一段草稿裏先選 **睏** 再選 **觉**, 也會記到 **睏觉**.

<a name="learning"></a>

## 學習模式

按 `Ctrl+Grave` 開啟選單. 如果選項收在同一行, 先選該行展開. 中文和英文選單的第 4 項開關計算器, 第 5 項循環切換學習模式. 日語選單的第 2 項可切換同一模式.

| 目前模式 | 使用已有學習 | 寫入新學習 | 再選一次 |
| --- | --- | --- | --- |
| 留痕 | 是 | 是 | 匿名 |
| 匿名 | 是 | 否 | 忘却 |
| 忘却 | 否 | 否 | 留痕 |

只想改變本次輸入時, 在草稿開頭輸入 `tT` 使用匿名模式, 或輸入 `fF` 使用忘卻模式. 例如 `tTnihao` 沿用平時的排序, `fFnihao` 使用基礎詞庫與已啟用的詞彙包. 先選一部分後, 餘碼仍受保護, 直到整份草稿上屏或取消.

同一前端的不同窗口和語言共用選單狀態, 兩套前端分別保存. 提高保護立即生效, 降低保護從下一份草稿開始. 留痕時草稿沒有額外的模式提示. 這些模式只影響輸入法的學習, 上屏文字仍會交給目前的應用程式.

<a name="spelling"></a>

## 拼音改音

輸入中文拼音時, 墨芯一律把 `ing` 切成 `in` + `g`, 把 `eng` 切成 `en` + `g`. 平常拼作 -ing 或 -eng 的音節, 請打 -in 或 -en. 在這兩種拼寫裏, 打出的 `g` 會歸到下一段, 可以當下一段的聲母. 這只影響打法, 詞典讀音仍是國語.

| 詞 | 輸入 | 切分 |
|---|---|---|
| 平 | `pin;` | `pin` |
| 風 | `fen;` | `fen` |
| 蘋果 | `pinguo` | `pin` + `guo` |
| 風格 | `fenge` | `fen` + `ge` |
| 東 | `dong;` | `dong` |

- `ang`、`ong` 照舊保留 `g`, 例如 `dong;`.
- 想自己標出分界, 可輸入 `pin/guo` 或 `fen/ge`.
- 表中的拼寫請連續輸入. 加號表示兩個音節在哪裏分開.
- 結尾的 `;` 要求左邊是完整拼寫, 可以包含好幾個音節. `pin;`、`fen;` 只是特意測試單一音節.

在墨芯或官方小狼毫試打 `pinguo`. 第一次按 `Tab` 回到開頭, 第二次停在 `pin` 後面.

日語模式用拼音查漢字時, `vmin` 可選 **明**, `vfen` 可選 **風**. 日語羅馬字和英文仍沿用各自的拼法.

**快速檢查.** `pin;` 可選 **平**, `fen;` 可選 **風**. 在 `ping;` 或 `feng;` 多打一個 `g`, 就無法以這個全拼選到該字. 單打 `ping` 時, 候選還可能包含英文單字和補全詞.

<a name="brackets"></a>

## 在墨芯取字後接着拼

輸入 `haode[`. 括號仍在草稿, 候選窗也保留 **好的** 等完整詞. 每一行的首字是目前取出的部分, 隨附主題會把其餘字顯示為灰色, 譬如這裏的 **的**. 其他主題可自訂這個顏色. 按 `Space` 送出反白行所取的字, 按候選數字則送出該行所取的字.

如果想接着拼, 直接輸入 `ba`. 在 `haode[ba` 這個草稿裏, **好吧**、**高吧**、**搞吧** 都可能出現. 到這一步才選你要的結果.

如果反白的詞只對應草稿前段的拼音, 按 `[` 可預覽它的首字. 按 `Space` 確認後, 剩餘拼音仍在草稿裏, 可以接着選詞.

輸入 `jintianxiayu`, 看 **今天下雨** 這一行的變化.

| 拼音後的括號 | 取出的部分 | 按鍵的作用 |
| --- | --- | --- |
| `[` | 今 | 從首字起取. |
| `[[` | 今天 | 再按起始方向的括號, 範圍加寬一字. |
| `[[]` | 天下 | 按另一個括號, 整段平移一字. |
| `[[]]` 或 `[[]]]` | 下雨 | 各行到自己的詞尾即停. |
| `]]` | 下雨 | 從詞尾起取兩字. |
| `]]]` | 天下雨 | 再按一次右括號, 從詞尾起取三字. |

拼寫標記可以和括號放在同一個邊界. 例如輸入 `haode[;]`, `;` 核對全拼, `[]` 移到第二字. 選 **好的** 這一行會送出 **的**.

`Backspace` 撤回最後一個括號. 在 `haode[]ba` 按 `Tab`, 依次停在 `hao|de[]ba`、`haode[]|ba`、`haode[]ba|`. 這裏的 `|` 表示游標. 每份中文或日語草稿最多容納 20 個括號, 與預設的 48 個待選拼寫字母分開計算.

<a name="japanese"></a>

## 日語

按 `Ctrl+E` 進入日語, 按 `Ctrl+R` 回到中文方案.

| 輸入 | 候選或結果 |
| --- | --- |
| `kana` 或 `KANA` | **かな** 或 **カナ**. 小寫輸入平假名, 大寫輸入片假名. |
| `xa` 或 `xXaA` | **ぁ** 或 **ぁァ**. 用 `xX` 可連續輸入一串小假名. |
| `qnihon` 或 `qQTaBeRu` | **日本** 或 **食べる**. `q` 用日語讀音查詞, `qQ` 讓後續拼寫都留在查詞模式. |
| `vshan` | 以中文拼音找到 **山**. 反白後, `Shift+Enter` 送出音讀 `山 (さん)`, `Ctrl+Enter` 送出訓讀 `山 (やま)`. |
| `kuten` 或 `touten` | 依名稱選日語句號 (U+3002) 或頓號 `、`. |

另起日語草稿, 輸入 `kagikakko` 可選直角引號的前引號 (U+300C) 或後引號 (U+300D). 輸入 `dasshu` 可選一條或兩條橫線 (U+2015).

較長的拼音查詢可以 `vV` 開頭. 結尾加小寫 `v` 查逐字讀音, 加大寫 `V` 查整詞讀音. 在單字 `v` 查詢中, `Ctrl+Shift+Enter` 可連同候選註解送出. 在墨芯按 `Shift+1`, 會對第 1 行執行 `Shift+Enter`. 按 `Ctrl+1` 則對同一行執行 `Ctrl+Enter`. 換成當頁其他行的數字即可指定該行.

**在墨芯逐段組出 食べ物.** 開一個空白編輯器, 便能看清楚哪一步才上屏.

| 操作 | 候選窗的變化 | 寫入編輯器的文字 |
| --- | --- | --- |
| 輸入 `vshi'be'vwu`. | 共三段. `vshi` 和 `vwu` 用中文拼音查漢字, `be` 用日語羅馬字. | 尚未寫入. |
| 按 `Tab`, 找到 **食** 後按其候選數字, 需要時可翻頁. | 已選 **食**, 餘下 `be'vwu`. | 尚未寫入. |
| 按 `Tab`, 再按 `Space` 選 **べ**. | 已選 **食べ**, 餘下 `vwu`. | 尚未寫入. |
| 按 `Tab`, 以候選數字選 **物**. | 草稿結束. | **食べ物** |

新的一段要用拼音, 須再加 `v`. 在 `vxi'an` 選 **西** 可得到 **西あん**. 在 `vxi'van` 選 **西** 和 **安** 可得到 **西安**. 在墨芯的日語方案取字時, 另起草稿輸入 `qtabemono`, 看 **食べ物** 這一行. 在原拼寫後加 `[]` 會取 **物**, 加 `[[` 則取 **食べ物**, 兩個漢字之間的假名也會保留.

在任一前端輸入整詞查詢 `vVyinhuaV`, 反白 **映画** 後按 `Shift+Enter` 或 `Ctrl+Enter`, 就會插入 `映画 (えいが)`. 原生 Stellae 還能用方括號查詢詞中的一部分. 輸入 `qtabemono[]` 並反白 **食べ物**, 按 `Ctrl+Enter` 會得到 `物 (もの)`, 按 `Shift+Enter` 則改查選取範圍的音讀.

在 `vV` 查詢中加入或刪除末尾的 `v` 或 `V`, 會在目前這一行切換讀音顯示. 在 `v`、`vV`、`q`、`qQ` 查詢中移動游標也會保留目前頁碼和反白候選.

<a name="tools"></a>

## 查字、輸入符號和計算

在中文模式另起草稿. 工具前綴區分大小寫.

| 輸入 | 如何使用 |
| --- | --- |
| `uUmuwei` | 按部件查字. `mu` 和 `wei` 可以找到 **梶**, 需要時可翻頁. 在 `uU` 後也可用筆畫碼, `h` 為橫、`s` 為豎、`p` 為撇、`n` 為捺、`z` 為折. 末尾加 `U` 可看已收錄的讀音. |
| `U68B6` | 以十六進位 Unicode 碼位直接找 **梶**. 按 `Space` 送出反白字元, 按 `Ctrl+Enter` 可附上碼位. |
| `cC8/2` | 候選有 `8/2=4` 和 `4`. 用方向鍵選擇, 再按 `Space` 送出. |
| `alpha`、`pi`、`partial` 或 `juhao` | 依名稱找 **α**、**π**、**∂** 或中文句號 (U+3002). 名稱同時是拼音時, 符號可能在後面的候選頁. |

**反查.** 輸入 `uUmumu` 並反白 **林**, 按 `Ctrl+Enter` 會插入附有筆順的 `林 (hspnhspn)`. 另起草稿輸入 `uUmumuU`, 再反白 **林**, 同一個鍵會插入 `林 (lin2)`, 按 `Space` 則只插入 **林**. 這裏的聲調寫法比較特別, 一聲是 `1`, 二聲是 `2`, 三聲寫成 `3/4`, 四聲寫成 `5/6`, 並以 `v` 代表 ü, 例如 `nv3/4`. 有些字會列出多個讀音.

輸入 `uUyiba`, 翻頁反白 **袚** 後加 `U`, 原位置會顯示 `bo1 / fu2`. 把游標移到 `uUyiba|U` 仍可查看讀音. 刪除末尾的 `U` 會恢復拆字提示, 頁碼和反白位置都保留.

**Unicode.** 輸入大寫 `U`, 再接 2 至 6 位十六進位數字, `A`-`F` 大小寫皆可. 每多輸入一位數字, 碼位就跟著延長. 像 `U68B` 這樣較短的碼, 清單也可能列出多一位數字的字元, 其中包括 `梶 (U+68B6)`. 輸入 `U68B6` 並反白 **梶** 後, 按 `Space` 插入 **梶**, 按 `Ctrl+Enter` 插入 `梶 (U+68B6)`, 按 `Enter` 則插入原文 `U68B6`.

**計算機.** 以 `cC` 開頭即可使用內建計算機, 不需要數學詞彙 DLC. 它支援四則運算、`^`、括號、階乘 (`!`)、平方根 `sqrt`、以弧度計算的三角函數 (可用 `pi`)、`gcd`、組合數, 以及常用對數 `log(x)`、自然對數 `ln(x)` 和指定底數的 `log(base,x)`. 例如 `cC5!` 得 120, `cCsin(pi/2)` 得 1, `cCcomb(5,2)` 得 10.

開啟 `算 on` 後, 在中文模式用數字或運算符號開始草稿即可計算. 字母開頭仍可正常打字. 手動輸入 `cC` 時, 第一個算式字元會取代前綴. 在 `cC1` 按一次 `Backspace` 會回到 `cC`, 再按一次才退出. 也可組合使用前綴, 例如 `tTcC8/2`.

輸入的數字會接在算式後面. 用方向鍵選擇算式或結果, 再按 `Space` 或 `Enter` 送出. 算式未完成時, 例如 `cC8+`, 按 `Space` 可以繼續輸入, 按 `Enter` 則會連同錯誤訊息一起送出算式.

<a name="dlc"></a>

## 詞庫擴充包 (DLC)

四個詞庫均支援本版, 可按需安裝. 詩詞提供兩種容量.

| 擴充包 | 內容 | 試打 | 結果 |
|---|---|---|---|
| [`math`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-math-2026.12.08.2.zip) | 數學詞彙, 附英文拼字校正索引 | `tezhenzhi` | 特徵值 (eigenvalue) |
| [`physics`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-physics-2026.12.08.2.zip) | 物理詞彙, 附英文拼字校正索引 | `guangsu` | 光速 (speed of light) |
| [`computer`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-computer-2026.12.08.2.zip) | 電腦詞彙, 附英文拼字校正索引 | `luyouqi` | 路由器 (router) |
| [`poetry_mini`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | 經典選本與常見引句 | `chuangqianminyueguang` | 床前明月光 |
| [`poetry_standard`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip) | 歷代詩詞完整詞庫 | `chuangqianminyueguang` | 床前明月光 |

**墨芯設定中心 > 詞庫擴充**

1. Standard 已附五個 ZIP, 可在安裝時或設定中心直接勾選. Mini 可按 **選擇 ZIP** 開啟本機詞庫包.
2. 勾選需要的詞庫. 詩詞 Mini 和標準版共用 `stellae_dlc/poetry`, 只能勾選一種. 切換時可以對照版號和詞條數.
3. 按 **套用變更**. 更新時選 **更新...** 並指定本機檔案. 移除時取消勾選. 確認清單後, 墨芯會一次部署所選變更.

遇到個人修改, 設定中心會保留原檔案. 部署失敗時會嘗試還原原詞庫並重新部署. **個人詞典** 管理學習記錄, 可單獨匯入、匯出或還原快照.

要確認裝了哪一版, 開啟該目錄下的 `manifest.tsv`. Mini 的 `revision` 以 `-mini` 結尾, 標準版只寫版號. `cn-rows` 是詞條數.

`tezhenzhi` 和 `chuangqianminyueguang` 都按 -in/-en 打法, **徵** 打 `zhen`, **明** 打 `min`. 有些詞也可能來自基礎詞庫或你學過的詞, 所以打得出來不代表擴充包已經生效, 請核對檔案位置, 並在該前端完成重新部署.

**手動安裝 (適用於兩種前端)**

1. 開啟目前使用的前端的用戶資料夾. 墨芯可從開始功能表的墨芯群組選 **用戶文件夾**. 將每個 ZIP 解壓縮到這裏, 保留模組內的檔案結構.
2. 確認詞典路徑剛好是 `stellae_dlc/<pack>/words.dict.yaml`, 例如 `stellae_dlc/math/words.dict.yaml` 或 `stellae_dlc/poetry/words.dict.yaml`.
3. 在同一個前端重新部署. 使用墨芯時, 在開始功能表的墨芯群組選 **重新部署**. 使用官方小狼毫時, 執行小狼毫自己的重新部署指令.

原生 Stellae 和官方小狼毫都有在用的話, 要在每個需要擴充包的設定裏分別安裝, 再重新部署.

**更新或移除**

- 更新時, 只替換該模組整個資料夾, 例如 `stellae_dlc/poetry`, 再重新部署.
- 移除時, 只刪掉該資料夾, 再重新部署. 你學過的詞仍可能出現.

<a name="fonts"></a>

## 候選字型

1. 開啟 **墨芯設定中心 > 外觀與字型 > 字型與配色**.
2. 分別為 **候選字**、**序號** 和 **註釋** 選擇字型和字級. 可以用內建的 Noto Sans CJK 系列, 也可以選 Windows 已安裝的其他字型.
3. 對照中文橫排和日文直排的即時預覽. 選 **跟隨候選字** 可讓序號或註釋沿用候選字型. 註釋字級選 **自動** 時, 中文用 12 pt, 英文用 14 pt. 選定具體字級後, 切換模式會保留該字級.
4. 按 **確定** 套用變更. 按 **復原本次變更** 可繼續試選, 按 **取消** 則退出.

在 **墨芯設定中心 > 外觀與字型 > 分組字型** 中, 分別為拉丁字母、希臘字母和公式符號選擇系統字型. 用 **新增字型** 增加後備字型, 用上下箭頭調整順序. 每個字元從上往下找, 都找不到或清單為空時沿用原候選字型. 預設以 Latin Modern Roman 10 顯示拉丁字母, 以 Latin Modern Math 顯示希臘字母和公式符號. 可對照預覽中的 `φ` 和 `ϕ`, 再按 **套用字型**. 字型只影響顯示, 不改變送出的字元和中日韓字形設定.

在 **外觀與字型 > 字型管理** 中, 勾選要為目前 Windows 使用者安裝的字型. Standard 附思源黑體 SC、思源宋體 SC、Noto Sans、Inconsolata、更紗等距 SC 和霞鶩文楷 GB, 六項預設均不勾選. Mini 可按 **開啟字型包** 選擇 `stellae-dlc-fonts-VERSION.zip`, 也可與同版安裝程式放在同一資料夾.

**已安裝** 表示由墨芯安裝, **已安裝 (Windows)** 表示透過其他方式安裝. 若要從目前帳戶移除字型, 取消勾選後按 **套用變更**, 核對列出的樣式再確認. 移除會影響使用這些字型的其他應用程式. 若狀態帶有連結, 可按連結開啟 Windows 字型設定.

若要改用墨芯提供的字型, 等狀態變成 **可安裝** 後重新勾選, 再按 **套用變更**. 墨芯只能裝回套件內的樣式. Latin Modern Roman 10 只含 Regular.

![同一組樣字在預設、SC、TC 和 HK 候選字型下的對照](../../schemes/config/pc/preview/candidate_font.png)

- 字型決定候選字的樣子. 要切換 SC / TC 輸出, 請按 `Ctrl+Shift+F`.
- 只換字型時, 候選框會重新整理, 打到一半的內容會保留. 升級後也會保留你選的字型.
- 在 Windows 10 1607 及以上版本, 安裝程式預設勾選三項字型, 離線安裝到目前 Windows 使用者的字型庫. Noto Sans CJK Regular 提供五種候選字形, Latin Modern Roman 10 用於拉丁字母, Latin Modern Math 用於希臘字母和數學符號. 每組預設只有一個首選字型. 取消勾選會略過安裝, 現有字型仍可在其他應用程式中使用. 升級時沿用上次選擇.
- 若罕見字顯示為方框, 可在 Windows 另外安裝後備字型 `Jigmo2.ttf` 和 `Jigmo3.ttf`. [下載 Jigmo 字型](https://kamichikoichi.github.io/jigmo/)

原生墨芯在 **輸入偏好** 中選擇字形. 若已在 **外觀與字型 > 字型與配色** 中單獨指定字型, 對應的候選字、序號或註釋優先使用個人設定. 若只想更改官方小狼毫的候選文字字型, 請在 `weasel.custom.yaml` 現有的 `patch:` 下加入 `"style/font_face": "Noto Sans CJK HK"`, 保留其他項目後重新部署. 該字型必須已經安裝.

墨芯將個人設定寫入 `stellae.custom.yaml`. 小狼毫使用 `weasel.custom.yaml`. 兩邊共用的字型欄位是 `style/font_face`、`style/label_font_face`、`style/comment_font_face`, 對應字級欄位把 `_face` 換成 `_point`.

<a name="themes"></a>

## 候選框皮膚

在 **墨芯設定中心 > 外觀與字型** 選擇主題, 查看配色後按 **套用主題**. 夜航以深藍色為底, 墨白則以黑色標出淺色背景上的當前候選.

開啟 **字型與配色**. 選好皮膚後, 按 **背景**、**候選字**、**高亮字** 或 **註釋** 調色. 兩個範例會立即更新. 調色只改選中的皮膚, 保留原有透明度.

| 墨芯 / Rime Stellae (`reference_gray`) | 櫻粉 / Sakura (`stellae_sakura`) |
| --- | --- |
| ![灰底, 暖色標示當前候選](../../schemes/config/pc/preview/color_scheme_reference_gray.png) | ![淡粉色背景](../../schemes/config/pc/preview/color_scheme_stellae_sakura.png) |

| 霧紫 / Lavender (`stellae_lavender`) | 夜航 / Night (`stellae_night`) |
| --- | --- |
| ![淡紫色背景](../../schemes/config/pc/preview/color_scheme_stellae_lavender.png) | ![深藍色背景](../../schemes/config/pc/preview/color_scheme_stellae_night.png) |

| 絳星 / Crimson (`stellae_crimson`) | 墨白 / Mono (`stellae_mono`) |
| --- | --- |
| ![深色背景, 絳紅色選取區](../../schemes/config/pc/preview/color_scheme_stellae_crimson.png) | ![淺色背景, 黑色選取區](../../schemes/config/pc/preview/color_scheme_stellae_mono.png) |

在預設皮膚 (`reference_gray`) 下輸入 `haode[`. 在 **好的** 這一行, **好** 保留原來的字色, **的** 變成灰色, 因為它在選取範圍之外.

想讓這個灰色深一點, 把下面縮排的那一行加進 `stellae.custom.yaml` 現有的 `patch:` 區塊, 保留原本的項目, 再重新部署.

```yaml
patch:
  "preset_color_schemes/reference_gray/bracket_inactive_text_color": 0xff808080
```

這樣會把範圍外的文字從 `0xffb3b3b3` 調深為 `0xff808080`. 色碼採用 `0xAABBGGRR` 格式. 若要淺色模式用 Sakura、深色模式用 Night, 將以下兩行加入原有的 `patch:` 區塊, 再重新部署.

```yaml
  "style/color_scheme": stellae_sakura
  "style/color_scheme_dark": stellae_night
```

官方小狼毫的 Stellae 設定檔同樣內建這六款具名主題. 想在淺色模式使用 Sakura, 深色模式使用 Night, 請在 `weasel.custom.yaml` 的 `patch:` 下加入與範例相同的 `style/color_scheme` 和 `style/color_scheme_dark` 項目, 然後重新部署. 逐字方括號顏色只有原生 Stellae 提供.

<a name="setup"></a>

## 升級和詞典管理

升級原生 Stellae 時, 請執行與你所用版本相符的整合安裝程式. 已學習的詞語、原先的候選字型和自訂設定都會保留. 建議先備份用戶資料夾, 並合併安裝程式回報有衝突的自訂檔案. 只含方案的 ZIP 也能更新現有的原生安裝. 方括號預覽需要相符的前端, 因此兩種前端請各自使用自己的用戶資料夾. 本版墨芯的方案壓縮檔是 `stellae-2026.12.27.1-schemes.zip`.

**首次在小狼毫使用墨芯.** 安裝官方小狼毫 0.18.0 後, 開啟 `stellae-2026.12.27.1-official-weasel-schemes.zip`, 將 `FreshUserProfile/` 裡的內容複製到空的用戶資料夾. 重新部署一次, 預設進入 **墨芯基底** (`cn_stellae`). 輸入 `nihao`, 首選應為 **你好**.

**更新現有小狼毫.** 先備份用戶資料夾, 保留已學習的詞典, 再以 `payload/` 的檔案更新. 從 `samples/` 的 `weasel.custom.yaml`、`default.custom.yaml` 和 `rime.lua` 合併所需的項目, 然後重新部署. 如果設定檔非常舊, 請參照 `tools/upgrade/` 裏的離線遷移說明. [小狼毫安裝與遷移](https://github.com/unknownnumbers/rime-stellae/blob/v2026.12.27.1/schemes/docs/official-weasel.md)

**用戶詞典管理.** 在原生 Stellae 中, 從開始功能表開啟用戶詞典管理, 再選擇要管理的詞典, 中文為 `cn_stellae`, 英文為 `en_intelligence`, 日文漢字為 `jp_kanji`. 你可以用備份功能建立詞典快照, 也可以匯出或匯入詞語清單.

要用命令管理詞典, 在安裝目錄開啟 PowerShell. 備份命令會輸出快照路徑. 匯出和匯入使用以定位字元分隔的詞條檔案. 範例中的檔名可以替換.

```powershell
.\StellaeDeployer.exe /dict list
$snapshot = .\StellaeDeployer.exe /dict backup cn_stellae
.\StellaeDeployer.exe /dict export cn_stellae ".\words.txt"
.\StellaeDeployer.exe /dict import cn_stellae ".\new-words.txt"
.\StellaeDeployer.exe /dict restore "$snapshot"
```

按需要單獨執行這些命令. 還原和匯入會合併至目前的詞典. 單獨使用 `/dict` 可開啟圖形介面.

在留痕模式下, `Shift+Del` 和 `Ctrl+Del` 都只處理目前反白中文詞的這個讀音. **墨芯**重設該讀音的學習, 再選時從第一次算起. **官方 Weasel** 停用該筆學習, 再選時恢復原次數並加一. 例如刪除 `minchao` 下的明朝學習記錄, `minzhao` 下的記錄會保留. 基礎詞典仍提供明朝.

開始功能表的墨芯群組另有 **用戶資料同步**.

<a name="help"></a>

## 疑難排解

**只能打出英文字母.** 在文字編輯器按 `Win+Space` 選對輸入法. 墨芯顯示紅色 **A** 時, 按 `Ctrl+Space` 返回. 若顯示藍色 **En**, 輕按一次 `Shift`. 再輸入 `nihao` 檢查候選是否有 **你好**. 小狼毫請選中文方案, 並確認已切到中文模式.

**重新開機後找不到方案.** 從出問題的前端開啟用戶資料夾, 檢查該方案和詞典檔案是否在這裏. 若有缺漏, 合併或重新安裝對應的方案套件, 重新部署, 再選 `cn_stellae` 測試 `nihao`. 若兩個前端都在用, 請分別檢查各自的用戶資料夾.

**一按括號就送出一個字.** 在官方小狼毫, 對完整詞按括號便會取出首字或末字. 若要先看整詞並接着拼, 請在 `Win+Space` 選 **Rime stellae**. 若舊版墨芯也出現這個情況, 請用此版本的整合安裝器更新.

**長草稿無法再加字.** 預設上限按尚未選取的部分計算. 中文和日語各為 48 個拼寫字母, 英文和 `uU` 查字各為 64 個字元, `cC` 算式為 256 個字元, `U` 後可輸入 6 位十六進位數. 達到上限仍可修改草稿或選詞. 墨芯的中日文括號另計, 每份草稿可用 20 個.

> 本專案由人類與 AI 協作產生. 部分 AI 提出的內容可能尚未經人工審核. 若有錯誤或疏漏, 敬請見諒.
