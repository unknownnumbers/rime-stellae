# Rime Stellae user guide

[English (en)](Manual.en.md) | [Traditional Chinese (zh-TC)](Manual.zh-TC.md) | [Simplified Chinese (zh-SC)](Manual.zh-SC.md)

Windows version `2026.12.29.1`

[First word](#start) | [Chinese and English](#typing) | [Learning modes](#learning) | [Typing -ing and -eng](#spelling) | [Bracket selection](#brackets) | [Japanese](#japanese) | [Lookup and calculator](#tools)

[Vocabulary DLC](#dlc) | [Candidate fonts](#fonts) | [Themes](#themes) | [Upgrades and learned words](#setup) | [Troubleshooting](#help)

<a name="start"></a>

## Type your first word

1. Open a text editor. Press `Win+Space` and choose **Rime stellae**. If you installed the Stellae profile for official Weasel, choose **Weasel**.
2. In Chinese mode, type `nihao`. The letters form a draft. Find **你好** in the candidate window.
3. Press `Space` if **你好** is highlighted, or press the number beside it. **你好** now appears in the editor. Other words may move up the list as the input method learns.

The native installer supports 64-bit Windows and includes clients for 32-bit applications. Choose the package that matches your setup. [Download the published version](https://github.com/unknownnumbers/rime-stellae/releases/tag/v2026.12.29.1)

| Feature | Native Stellae | Official Weasel with the Stellae profile |
| --- | --- | --- |
| Install | Choose Standard for all offline packs or Mini for the base scheme and three default fonts. | With Weasel installed, use `stellae-2026.12.27.1-official-weasel-schemes.zip`. See [profile setup](#setup). |
| Default candidate window | Chinese has 5 horizontal entries. English has 6 vertical entries. Japanese uses a vertical list. | 6 vertical entries across modes. |
| Brackets on a complete Chinese word | Preview a span, change its width, or keep typing before committing. | `[` immediately commits the first Han character of the highlighted word. `]` commits the last. |

In Firefox, the Stellae frontend keeps the candidate window near the caret when a long filename scrolls inside a narrow text field. Install the frontend update to get this fix.

<a name="preferences"></a>

### Windows language, output and glyphs

Open **Stellae Settings > Input preferences** from Start or the tray. For example, you can use traditional output and `HK` glyphs in the French (France) group. Select **Apply changes** to save or **Revert** to discard pending edits.

- **Windows language group** Determines where Stellae appears in `Win+Space`. Choose any specific Windows locale with its own language ID. The default is Hong Kong (zh-HK).
- **Default output** Choose simplified Chinese (SC) or traditional Chinese (TC). A fresh install starts in SC. `Ctrl+Shift+F` toggles the current session.
- **Appearance > Script fonts > CJK** sets the candidate glyphs. The choices are `SC` (default), `TC`, `HK`, `JP` and `KR`. Compare the same eight characters in your primary CJK font. The default is Noto Sans CJK. Look closely at "返" and "花". The glyph setting leaves the output script unchanged. Apps render inserted text with their own fonts.

To set preferences from PowerShell, run these commands in the installation folder. Each option can be used on its own. The installer accepts the same options. Uppercase `/S` requests silent installation.

```powershell
.\StellaeSetup.exe /group:fr-FR /t /glyph:HK
.\StellaeSetup.exe /s
```

<a name="typing"></a>

## Chinese and English

Type `moxin` to find **墨芯**. For a shorter candidate list, type `moxin;` to confirm the full spelling. In English mode, type `stellae` to find **stellae**.

| What you want to do | Keys |
| --- | --- |
| Switch between Chinese and English word suggestions | Tap either `Shift` key on its own in the Chinese scheme. Native Stellae shows a blue **En** for English suggestions. |
| Type literal keys such as `/` | On native Stellae, `Ctrl+Space` clears the draft and switches to the red **A**. Press it again to return to the previous Chinese or English mode. Official Weasel handles this shortcut itself. |
| Switch between SC and TC output | Press `Ctrl+Shift+F`. A fresh profile starts with SC output. |
| Move through a candidate list | `Up` or `Down` highlights an entry. `Page Up` or `Page Down` changes pages. A number selects its entry on the current page. In an ordinary word list, `,` and `.` highlight the previous and next entry. |
| Edit a Chinese draft | From the end, `Tab` wraps to the start. Press it again to reach the end of the selected text or the first syllable. `Shift+Tab` moves back. |

While composing, `Ctrl+A` and `Ctrl+D` work like `Left` and `Right`, and `Ctrl+G` works like `Backspace`. When candidates are showing, `Ctrl+W` pages back and `Ctrl+S` pages forward. In ordinary Chinese and English word lists, `=` also pages forward. `-` types a hyphen until the current draft has visited a later page, and after that it pages back. Type `shi`, press `=` and then `-` to see it work.

**Pinyin.** Type a full word or use initials. A fresh profile favors exact spellings. For example, `she` shows **射** on the first page. Selecting **适合** can move it ahead of those exact matches in SC. If a draft has several possible readings, add a mark where the spelling matters.

| Mark | Try it | What it does |
| --- | --- | --- |
| `'` | `xi'an` gives **西安**. | Separates two syllables explicitly. |
| `/` | `xian/ren` offers **先人**. | Fixes the preceding complete syllable as `xian`. |
| `;` | `wenti;s` offers **问题是** or **問題是**, according to output script. | Requires full spelling across `wenti`. The final `s` can still be an initial. |

A boundary can carry several different marks. Typing `hao;;` leaves `hao;` in the draft. `Backspace` removes one mark at a time. With `Caps Lock` on, adding `/` or `;` to pending uppercase pinyin converts it to lowercase and applies the mark. To enter a literal slash after a word, commit the word first, then use the red **A** on native Stellae.

On the Chinese draft `xiao/`, `Enter` sends the literal spelling `xiao/`. `Tab` and `Backspace` still work with `Caps Lock` on.

Type `ben`, `pen`, `men` or `fen` for 本, 盆, 门 or 分. Use `bong`, `pong`, `mong` or `fong` for 崩, 碰, 梦 or 风. The spelling `feng` splits into `fen` and `g`. Use `ten` for 疼 and `tong` for 痛.

Both schemes now specify whole-word readings for 8,519 entries. With an empty learning history, `hangye` puts 行业 first and `xinye` puts 兴业 first. You can still select and learn 行业 under `xinye`. Both `minchao` and `minzhao` offer 明朝.

**Abbreviations and typos.** `ken` can offer **可能**, and the slip `buuhao` can still offer **不好**. Abbreviated or corrected matches aren't always first, so page through the list if needed.

**Choose a phrase in parts.** Type `womenzaikaolv` and select **我们在** (**我們在** with TC output). Nothing is sent to the editor yet. `kaolv` stays pending, and the list now offers **考虑** / **考慮**. Selecting it completes the draft.

At the end of the draft, `Backspace` deletes the last letter. Press `Tab` twice to reach the boundary after the selection. There, `Backspace` reopens the last choice with its spelling intact. To discard the pending letters and send just the selected text, press `Esc` and then `Enter`.

After inserting pinyin in the middle of a draft, press `Tab` to move one syllable into the remaining text. For example, `好的jin|shijie` becomes `好的jinshi|jie`. The bar marks the caret.

**English.** In English suggestion mode, `hepl` offers **help**, `WH` offers **WHERE**, and `btw` can expand to **by the way**. At the end of a word, `Space` commits the highlighted candidate and adds one space. Its number commits it without a trailing space. `Enter` sends the letters as typed, including a spelling such as `wheer`.

An English word can keep an apostrophe or hyphen, so `don't` and `well-being` go in as single words. When you type a plain `"` while writing Chinese, it enters punctuation.

With SC output, type `kunjiao` and choose **困觉** or **睏觉**. The two spellings learn separately. You can also choose **睏** and then **觉** within the same composition.

<a name="learning"></a>

## Learning modes

Press `Ctrl+Grave` to open the menu. If the options are grouped, select the group first. In Chinese or English, item 4 toggles the calculator and item 5 cycles through the learning modes. In Japanese, the learning mode is item 2.

| Current mode | Uses previous learning | Saves new learning | Select again for |
| --- | --- | --- | --- |
| 留痕 (normal) | Yes | Yes | 匿名 |
| 匿名 (anonymous) | Yes | No | 忘却 |
| 忘却 (ignore learning) | No | No | 留痕 |

For one draft, type `tT` for anonymous input or `fF` to ignore learning. For example, `tTnihao` uses your usual ranking and `fFnihao` uses the base dictionaries and enabled vocabulary packs. The prefix expires when the whole draft is committed or cancelled. A partial selection keeps the remaining text under the same protection.

The menu setting applies across windows and languages in the same frontend and is saved separately by each frontend. Stronger protection takes effect immediately. A less restrictive setting applies to the next draft. Normal input has no extra draft label. These modes control the input method's learning. The receiving application still gets the text you enter.

<a name="spelling"></a>

## Typing -ing and -eng

In Chinese pinyin, Stellae always reads `ing` as `in` + `g` and `eng` as `en` + `g`. For a syllable usually spelled -ing or -eng, type -in or -en. In either sequence, typing the `g` starts the next segment and can be its initial. This affects only typing, and dictionary readings stay standard Mandarin.

| Word | Type | Segments |
|---|---|---|
| 平 | `pin;` | `pin` |
| 风 / 風 | `fen;` | `fen` |
| 苹果 / 蘋果 | `pinguo` | `pin` + `guo` |
| 风格 / 風格 | `fenge` | `fen` + `ge` |
| 东 / 東 | `dong;` | `dong` |

- `ang` and `ong` stay the same and keep their `g`, as `dong;` shows.
- To mark a boundary yourself, type `pin/guo` or `fen/ge`.
- Type the examples continuously. The plus signs in the table show where the syllables meet.
- A trailing `;` needs the full spelling to its left, and that spelling can be several syllables long. `pin;` and `fen;` deliberately test just one.

Try `pinguo`. The first `Tab` moves to the start, and the second stops after `pin` in both Stellae and official Weasel.

In Japanese mode, when you look up kanji by pinyin, `vmin` offers 明 and `vfen` offers 風. Ordinary Japanese romaji and English keep their own spelling.

**Quick check.** `pin;` offers **平** and `fen;` offers **风** or **風**, depending on the output script. Leaving the extra `g` in `ping;` or `feng;` prevents this exact match. With plain `ping`, the list can also show the English word or completions.

<a name="brackets"></a>

## Take part of a word and keep typing in native Stellae

Type `haode[`. The draft still contains the bracket, and the list still shows whole words such as **好的**. The first character is active in each row. The bundled theme shows the remaining characters in grey, including **的** in this example. Other themes can choose their own colour. `Space` commits the highlighted row's active part. A candidate number commits that row's part.

To continue without choosing a row yet, type `ba` directly. With `haode[ba`, choices can include **好吧**, **高吧**, and **搞吧**. Select the complete result you want.

If the highlighted word covers only the beginning of your spelling, press `[` to preview its first character. Press `Space` to confirm it. The remaining spelling stays in the composition for your next selection.

Try `jintianxiayu` and follow the candidate **今天下雨**.

| Brackets after the spelling | Part selected | What changed |
| --- | --- | --- |
| `[` | 今 | Start at the first character. |
| `[[` | 今天 | Press the starting bracket again to widen the selection. |
| `[[]` | 天下 | Press the other bracket to move one character. |
| `[[]]` or `[[]]]` | 下雨 | Each row stops at its own edge. |
| `]]` | 下雨 | Starting from the end selects the last two characters. |
| `]]]` | 天下雨 | One more closing bracket widens the selection from the end. |

Spelling marks and brackets can share a boundary. In `haode[;]`, `;` checks the spelling and `[]` reaches the second character. Choosing the **好的** row sends **的**.

`Backspace` undoes the last bracket. On `haode[]ba`, successive `Tab` stops are `hao|de[]ba`, `haode[]|ba`, and `haode[]ba|`. Here `|` marks the caret. Each Chinese or Japanese draft accepts up to 20 brackets in total. They are counted separately from the default 48 pending spelling letters.

<a name="japanese"></a>

## Japanese

Press `Ctrl+E` to enter Japanese and `Ctrl+R` to return to the Chinese scheme.

| What to type | Candidate or result |
| --- | --- |
| `kana` or `KANA` | **かな** or **カナ**. Letter case selects hiragana or katakana. |
| `xa` or `xXaA` | **ぁ** or **ぁァ**. Use `xX` to keep a sequence of small kana together. |
| `qnihon` or `qQTaBeRu` | **日本** or **食べる**. Use `q` to look up a word by its Japanese reading. `qQ` keeps the rest of the draft in word lookup. |
| `vshan` | Find **山** by Chinese pinyin. With it highlighted, `Shift+Enter` gives `山 (さん)` and `Ctrl+Enter` gives `山 (やま)`. These are the on and kun readings. |
| `kuten` or `touten` | Choose the Japanese full stop (U+3002) or the comma `、` by name. |

In a fresh Japanese draft, type `kagikakko` and choose the opening or closing corner quote (U+300C or U+300D). Type `dasshu` for one or two horizontal bars (U+2015).

For longer pinyin lookups, start with `vV`. A final lowercase `v` requests character readings. A final uppercase `V` requests the reading of the whole word. In a single-character `v` query, `Ctrl+Shift+Enter` includes the candidate annotation. On native Stellae, `Shift+1` applies `Shift+Enter` to row 1, and `Ctrl+1` applies `Ctrl+Enter` to that row. Use another visible row number to target that row.

**Compose 食べ物 one segment at a time in native Stellae.** Start with an empty editor so you can see when the word is committed.

| Action | What the candidate window shows | Text added to the editor |
| --- | --- | --- |
| Type `vshi'be'vwu`. | Three segments. `vshi` and `vwu` use pinyin, and `be` uses Japanese romaji. | None yet. |
| Press `Tab`. Find **食**, paging if needed, and press its number. | **食** is selected and `be'vwu` is pending. | None yet. |
| Press `Tab` and select **べ** with `Space`. | **食べ** is selected and `vwu` is pending. | None yet. |
| Press `Tab` and select **物** by its number. | The draft closes. | **食べ物** |

A new segment needs its own `v` for pinyin. Selecting **西** in `vxi'an` can give **西あん**. Selecting **西** and **安** in `vxi'van` gives **西安**. For bracket selection in native Stellae, start a fresh `qtabemono` draft and follow **食べ物**. Appending `[]` selects **物**. Appending `[[` to the original spelling selects **食べ物**, including the kana between the two kanji.

In either frontend, type the whole-word query `vVyinhuaV`, highlight **映画** and press `Shift+Enter` or `Ctrl+Enter` to insert `映画 (えいが)`. Native Stellae can also use brackets to look up part of a word. Type `qtabemono[]`, highlight **食べ物** and press `Ctrl+Enter` for `物 (もの)`, or press `Shift+Enter` for the on reading of the active span.

Add or remove the final `v` or `V` in a `vV` lookup to change the readings on the current row. Moving the caret in `v`, `vV`, `q` and `qQ` lookups also keeps the page and highlighted candidate.

<a name="tools"></a>

## Find a character, type a symbol, or calculate

Start a fresh draft in Chinese mode. The prefixes are case-sensitive.

| Type | How to use the result |
| --- | --- |
| `uUmuwei` | Search by components. `mu` and `wei` bring up **梶**. Page through the list if needed. You can also enter strokes after `uU` using `h` for horizontal, `s` for vertical, `p` for left-falling, `n` for right-falling, and `z` for turning. A final `U` shows available readings. |
| `U68B6` | Enter a hexadecimal Unicode code point to find **梶** directly. `Space` inserts the highlighted character. `Ctrl+Enter` includes its code point. |
| `cC8/2` | Choose between `8/2=4` and `4`. Move with the arrow keys and press `Space` to commit. |
| `alpha`, `pi`, `partial` or `juhao` | Find **α**, **π**, **∂** or the Chinese full stop (U+3002) by name. If the name also matches pinyin, the symbol can appear on a later page. |

**Lookup.** Type `uUmumu`, highlight **林** and press `Ctrl+Enter` to insert `林 (hspnhspn)` with its stroke sequence. Repeat the lookup with a trailing `U`, typing `uUmumuU`, and the same key inserts `林 (lin2)`, while `Space` inserts only **林**. These readings mark tone one as `1`, tone two as `2`, tone three as `3/4` and tone four as `5/6`, with `v` standing for ü, as in `nv3/4`. Some characters list several readings.

Type `uUyiba`, page to **袚** and append `U` to see `bo1 / fu2` on the same row. Moving the caret to `uUyiba|U` keeps the readings visible. Removing the final `U` restores the component hint without losing your place.

**Unicode.** Type an uppercase `U` followed by 2 to 6 hex digits, using `A`-`F` or `a`-`f`. Each digit you add extends the code, and a shorter code such as `U68B` can also list characters with one more hex digit, including `梶 (U+68B6)`. With `U68B6` typed and **梶** highlighted, `Space` inserts **梶**, `Ctrl+Enter` inserts `梶 (U+68B6)` and `Enter` inserts the literal `U68B6`.

**Calculator.** Start with `cC` to use the built-in calculator, which works without the math vocabulary DLC. It handles arithmetic, `^`, parentheses, factorials with `!`, square roots with `sqrt`, trigonometry in radians with `pi`, `gcd`, combinations and logarithms, using `log(x)` for base 10, `ln(x)` for natural logs and `log(base,x)` for a specified base. For example, `cC5!` gives 120, `cCsin(pi/2)` gives 1 and `cCcomb(5,2)` gives 10.

With `算 on`, starting a Chinese draft with a number or an arithmetic symbol opens the calculator. Letters still start a word. You can always enter `cC` manually. The first expression character replaces the prefix. Pressing `Backspace` in `cC1` brings back `cC`. Press it again to exit. You can combine prefixes, as in `tTcC8/2`.

Digits you type extend the expression. Use the arrows to choose the equation or the result, then press `Space` or `Enter` to insert it. If the expression is unfinished, as in `cC8+`, `Space` lets you keep typing and `Enter` sends the expression along with its error text.

<a name="dlc"></a>

## Optional vocabulary packs (DLC)

Choose the vocabulary you use. Poetry comes in two editions, and all four vocabulary modules work with this frontend.

| Pack | Covers | Try | Gives |
|---|---|---|---|
| [`math`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-math-2026.12.08.2.zip) | Math terms, plus an English spelling-correction index | `tezhenzhi` | 特徵值 / 特征值 (eigenvalue) |
| [`physics`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-physics-2026.12.08.2.zip) | Physics terms, plus an English spelling-correction index | `guangsu` | 光速 (speed of light) |
| [`computer`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-computer-2026.12.08.2.zip) | Computing terms, plus an English spelling-correction index | `luyouqi` | 路由器 (router) |
| [`poetry_mini`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | Selected and frequently quoted verse | `chuangqianminyueguang` | 床前明月光 |
| [`poetry_standard`](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip) | Full historical verse catalog | `chuangqianminyueguang` | 床前明月光 |

**Stellae Settings > Dictionary packs**

1. Standard includes these five ZIPs. Check the ones you need during setup or later in Settings. With Mini, use **Choose ZIPs** to open the local archives.
2. Check the packs you want. Poetry Mini and Standard share `stellae_dlc/poetry`. Choose one edition and compare its revision and entry count.
3. Select **Apply changes**. To update, choose **Update...** and select a local file. To remove a pack, clear its checkbox. Stellae deploys the batch once after confirmation.

The center preserves hand-edited files. If deployment fails, it tries to restore the previous packs and deploy them again. Use **User dictionaries** to import, export or restore learned entries separately.

To check which edition is installed, open `manifest.tsv` in that folder. The Mini edition has a `revision` ending in `-mini`. The Standard edition uses the revision number alone. The `cn-rows` field gives the number of entries.

`tezhenzhi` and `chuangqianminyueguang` follow the -in/-en rule, with `zhen` for 徵 and `min` for 明. Some entries may also come from the base dictionary or your learned words. A word showing up doesn't prove a pack is installed, so check the folder and complete redeployment in that frontend.

**Manual installation for either frontend**

1. Open the User Folder for the frontend you use. On native Stellae, choose **Rime stellae User Folder** from Start. Extract each ZIP there and keep the module's files together.
2. Make sure each dictionary is at exactly `stellae_dlc/<pack>/words.dict.yaml`, for example `stellae_dlc/math/words.dict.yaml` or `stellae_dlc/poetry/words.dict.yaml`.
3. Redeploy in the same frontend. For native Stellae, run **Rime stellae Deploy** from Start. For official Weasel, use Weasel's redeploy command.

If you use both native Stellae and official Weasel, install the pack and redeploy in each profile where you want it.

**Update or uninstall**

- To update, replace only that module's whole folder, such as `stellae_dlc/poetry`, then redeploy.
- To uninstall, remove only that folder, then redeploy. Words you've learned can still come up.

<a name="fonts"></a>

## Candidate fonts

1. Open **Stellae Settings > Appearance > Fonts and colors**.
2. Choose a font and size for **Candidate**, **Label** and **Comment**. You can use the bundled Noto Sans CJK families or another font installed in Windows.
3. Compare the live horizontal Chinese and vertical Japanese samples. Choose **Match candidate** to link a label or comment to the candidate font. **Auto** sets comments to 12 pt in Chinese and 14 pt in English. A specific size stays in effect when you switch modes.
4. Select **OK** to apply your changes, **Revert changes** to keep experimenting, or **Cancel** to leave.

Open **Stellae Settings > Appearance > Script fonts**. In **CJK**, select a family and then choose **Primary glyphs**. For example, select **Source Han Serif** and **HK** to preview its HK forms. Hover over a dimmed button to see whether the variant needs installation or the family has no such variant. Use **Add fallback** and the arrows to set the order. Fallbacks follow the selected glyphs when that variant is installed. Each regional fallback shows its active variant.

The other three lists select separate Windows fonts for Latin letters, Greek letters and math symbols. Latin letters default to Noto Sans. Greek letters and math symbols default to Latin Modern Math. Compare `φ` and `ϕ` in the live preview, then select **Apply fonts**. Use **Add font** and the arrows to set the order for each group. Each character uses the first font that has it. Missing characters and empty lists use the existing candidate font. These settings leave the text you enter and your CJK glyph preferences unchanged.

**Missing** means Windows cannot find the family. **Regular missing** means other styles remain. Your selections keep their order. **Fallback** names the next font used in the sample. For a bundled font, choose **Install** to review it in **Font library**, then choose **Apply changes**. The next time you open **Script fonts**, the preview uses the updated list.

Under **Appearance > Font library**, check fonts to install for your Windows account. Standard includes five optional collections plus Latin Modern Roman 10 and Inconsolata, all unchecked by default. Source Han Sans, Source Han Serif, Sarasa Gothic (proportional), Sarasa Fixed (monospaced) and Stellae Kai each cover SC, TC, HK, JP and KR. In **Script fonts > CJK**, select Stellae Kai and then a glyph variant. The previous Stellae WenKai collection stays installed until you uncheck it. To update a Stellae-managed Kai 0.100 or 0.101, keep the family checked, select **Update to 0.102**, then **Apply changes**. Selecting a collection unchecks its standalone copies installed by Stellae. Check a standalone copy again to keep it. Select **Apply changes** once to install the collections before removing the confirmed copies. Mini accepts `stellae-dlc-fonts-VERSION.zip` through **Open font ZIP** or beside the matching installer.

**Installed** marks fonts installed by Stellae. **Installed (Windows)** marks fonts installed separately. To remove a font from your account, clear its checkbox and select **Apply changes**. Review the listed styles before confirming. Other apps that use these fonts will also be affected. If the status is a link, select it to open Windows font settings.

To reinstall from Stellae, check the font once it shows **Available**, then select **Apply changes**. Stellae restores only bundled styles. Latin Modern Roman 10 includes Regular only.

![The same six characters in the default, SC, TC and HK candidate fonts](../../schemes/config/pc/preview/candidate_font.png)

- The font controls how candidates look. Press `Ctrl+Shift+F` to change the output between SC and TC.
- Changing only the font refreshes the candidate window and keeps your draft. Upgrades keep the font you chose.
- On Windows 10 version 1607 or later, the offline installer preselects three fonts for the current Windows user. Noto Sans CJK Regular provides the five CJK glyph variants, Noto Sans covers Latin letters, and Latin Modern Math covers both Greek letters and math symbols. Each group starts with one font. Clear a checkbox to skip installation. Existing fonts remain available to all your apps. Upgrades remember your choices.
- If a rare character appears as a box, install the optional `Jigmo2.ttf` and `Jigmo3.ttf` fallback fonts in Windows. [Jigmo fonts](https://kamichikoichi.github.io/jigmo/)

The installer sets the initial glyphs. Change them in **Appearance > Script fonts > CJK**. Individual font choices in **Stellae Settings > Appearance > Fonts and colors** take priority for their respective roles. To change only the candidate text font in official Weasel, add `"style/font_face": "Noto Sans CJK HK"` under the existing `patch:` in `weasel.custom.yaml`, keep the other entries and redeploy. The font must already be installed.

Stellae saves personal settings in `stellae.custom.yaml`. Weasel uses `weasel.custom.yaml`. Both accept `style/font_face`, `style/label_font_face` and `style/comment_font_face`. Replace `_face` with `_point` to set the corresponding size.

<a name="themes"></a>

## Candidate-window themes

In **Stellae Settings > Appearance**, preview the palettes, choose a theme and select **Apply theme**. Night has a dark blue background. Mono puts a black selection on a light background.

Open **Fonts and colors**. Select **Background**, **Candidate**, **Selected text** or **Comment** to adjust a color in the selected theme. Both samples update immediately. Your edits keep the original opacity.

| 墨芯 / Rime Stellae (`reference_gray`) | 櫻粉 / Sakura (`stellae_sakura`) |
| --- | --- |
| ![Grey background, warm highlighted text](../../schemes/config/pc/preview/color_scheme_reference_gray.png) | ![Pale pink background](../../schemes/config/pc/preview/color_scheme_stellae_sakura.png) |

| 霧紫 / Lavender (`stellae_lavender`) | 夜航 / Night (`stellae_night`) |
| --- | --- |
| ![Pale lavender background](../../schemes/config/pc/preview/color_scheme_stellae_lavender.png) | ![Dark blue background](../../schemes/config/pc/preview/color_scheme_stellae_night.png) |

| 絳星 / Crimson (`stellae_crimson`) | 墨白 / Mono (`stellae_mono`) |
| --- | --- |
| ![Dark background with a crimson selection](../../schemes/config/pc/preview/color_scheme_stellae_crimson.png) | ![Light background with a black selection](../../schemes/config/pc/preview/color_scheme_stellae_mono.png) |

In the default theme (`reference_gray`), type `haode[`. On the **好的** row, **好** keeps its active colour and **的** turns grey because it falls outside the selected span.

To make that grey darker, add the indented line below to the existing `patch:` block in `stellae.custom.yaml`. Keep your other entries, then redeploy.

```yaml
patch:
  "preset_color_schemes/reference_gray/bracket_inactive_text_color": 0xff808080
```

This darkens the inactive text from `0xffb3b3b3` to `0xff808080`. Colours use the `0xAABBGGRR` format. To use Sakura in light mode and Night in dark mode, add the following two lines to your existing `patch:` block, then redeploy.

```yaml
  "style/color_scheme": stellae_sakura
  "style/color_scheme_dark": stellae_night
```

Official Weasel's Stellae profile includes the same six named presets. To use Sakura in light mode and Night in dark mode, add the same `style/color_scheme` and `style/color_scheme_dark` entries shown in the example under `patch:` in `weasel.custom.yaml`, then redeploy. Per-character bracket colours are only available in native Stellae.

<a name="setup"></a>

## Upgrades and learned words

To upgrade native Stellae, run the integrated installer that matches your edition. It keeps your learned words, your previous candidate font and your customizations. Back up your user folder first, and merge any conflicting custom files the installer reports. A scheme-only ZIP can also refresh an existing native installation. Bracket preview needs the matching frontend, so give each frontend its own user folder. The native scheme archive for this edition is `stellae-2026.12.27.1-schemes.zip`.

**New Weasel setup.** Install stock Weasel 0.18.0. Copy the contents of `FreshUserProfile/` from `stellae-2026.12.27.1-official-weasel-schemes.zip` into Weasel's empty user folder. Redeploy once. **墨芯基底** (`cn_stellae`) is the default. Type `nihao` and check that **你好** appears first.

**Existing Weasel setup.** Back up your user folder, keep your learned dictionaries and update the files from `payload/`. Merge the entries you need from `weasel.custom.yaml`, `default.custom.yaml` and `rime.lua` in `samples/`, then redeploy. For a much older profile, follow the offline migration instructions in `tools/upgrade/`. [Weasel setup and migration](https://github.com/unknownnumbers/rime-stellae/blob/v2026.12.27.1/schemes/docs/official-weasel.md)

**Dictionary Manager.** In native Stellae, open Dictionary Manager from the Start menu and select the dictionary you want, `cn_stellae` for Chinese, `en_intelligence` for English or `jp_kanji` for Japanese kanji. Use its backup to save a snapshot of that dictionary, or export and import a word list.

To manage a dictionary from PowerShell, open the installation folder. Backup prints the snapshot path. Export and import use tab-separated lists. Replace the sample file names with your own.

```powershell
.\StellaeDeployer.exe /dict list
$snapshot = .\StellaeDeployer.exe /dict backup cn_stellae
.\StellaeDeployer.exe /dict export cn_stellae ".\words.txt"
.\StellaeDeployer.exe /dict import cn_stellae ".\new-words.txt"
.\StellaeDeployer.exe /dict restore "$snapshot"
```

Run these commands separately. Restore and import merge entries into your current dictionary. Run the deployer with `/dict` alone for the graphical manager.

With learning on, `Shift+Del` and `Ctrl+Del` both act on the highlighted Chinese word at its current reading. **Stellae** resets that reading. Selecting it again counts as the first use. **Official Weasel** disables the learned entry and restores its previous count plus one on reselection. For example, deleting the learned entry for 明朝 under `minchao` leaves `minzhao` intact. The base dictionary still offers 明朝.

**Sync User Profile** is also available from the native Start menu.

<a name="help"></a>

## Troubleshooting

**I only get Latin letters.** In a text editor, use `Win+Space` to select the named input method. On native Stellae, leave the red **A** with `Ctrl+Space`. If you see blue **En**, tap `Shift` once. Type `nihao` and look for **你好**. In Weasel, select the Chinese scheme and check that its Chinese mode is active.

**The schemes disappeared after a restart.** Open the user folder from the affected frontend. Check that its scheme and dictionary files are present in that folder. Merge or reinstall the matching scheme package if they are missing. Redeploy, select `cn_stellae`, and repeat the `nihao` test. If you use both frontends, repeat the check in each one's user folder.

**The bracket immediately sends one character.** This is the documented Weasel action on a complete word. To preview the whole word and continue typing, select **Rime stellae** in `Win+Space`. If an older native installation behaves this way, update it with the integrated installer for this edition.

**A long draft stops accepting more keys.** The default limit for pending input is 48 spelling letters in Chinese or Japanese, 64 characters in English or `uU` lookup, 256 characters in a `cC` expression, and 6 hex digits after `U`. You can still edit the draft or choose a candidate. In native Chinese and Japanese, brackets have their own limit of 20 per draft.

> This project is created through human-AI collaboration. Some AI-proposed content may not yet have been reviewed by a human. Please excuse any errors or omissions.
