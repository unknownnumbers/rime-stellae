# Rime Stellae / 墨芯

> 本專案由人類與 AI 協作產生. 部分 AI 提出的內容可能尚未經人工審核. 若有錯誤或疏漏, 敬請見諒.

[English (en)](README.en.md) | [Traditional Chinese (zh-TC)](README.md) | [Simplified Chinese (zh-SC)](README.zh-SC.md)

**[墨芯使用手冊](docs/manual/Manual.zh-TC.md)**

墨芯提供 Windows 的 Rime 前端與配套輸入方案. 前端提供 TSF 輸入、候選介面、方案部署與配置管理; 方案支援中文、英文、日語及查字工具. 可選擇前端與完整方案整合包, 或供官方 Weasel 使用的獨立方案 ZIP. 數學、物理、電腦及詩詞詞彙可透過 DLC 添加.

## 安裝與使用

- [墨芯 Standard](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-standard-installer.exe). 內含完整方案、三項預設字型、五個離線詞庫包及七款可選字型.
- [墨芯 Mini](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-mini-installer.exe). 相同的前端、完整方案及三項預設字型.
- [離線字型包](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-dlc-fonts-2026.12.29.1.zip). 供 Mini 按需加裝. Standard 已隨附.
- [墨芯完整方案 ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-schemes.zip), 供已安裝墨芯的用戶更新方案. 更新候選窗請執行安裝器.
- [官方 Weasel 0.18.0 方案 ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-official-weasel-schemes.zip), 依[安裝與合併說明](schemes/docs/official-weasel.md)使用.
- 詩詞 DLC 下載. [poetry_mini (經典選本與常見引句)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | [poetry_standard (歷代詩詞完整詞庫)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip)
- 支援 64-bit Windows, 並附 32-bit 應用相容元件.
- 前端版本為 `0.17.4.61052`. 目前公開的整合包版本為 `2026.12.29.1`, 內含 `2026.12.27.1` 版方案基底.

**設定與輸入**

- 在開始功能表開啟 **墨芯設定中心**. 新裝預設分組 `zh-HK`、簡體輸出和 `SC` 字形. 三項可分別修改. 選字形時, 同一組樣字會隨 `SC`、`TC`、`HK`、`JP`、`KR` 即時切換.
- 在 **詞庫擴充** 中勾選需要的詞庫, 按 **套用變更**. Mini 可選擇本機 ZIP. 取消勾選可移除.
- 兩套方案均提高了 `墨芯` 的初始詞頻. 尚無個人學習記錄時, 輸入 `moxin` 即可在第一頁選到 `墨芯`.
- 32 位和 64 位應用程式均透過 TSF 輸入. 安裝時可勾選 Noto Sans CJK Regular、Noto Sans 和 Latin Modern Math. 中文橫排 5 項、英文直排 6 項. [候選窗字體說明](docs/PC.md#候選窗字體)
- 配套方案的英文模式使用藍色 En 狀態圖標.
- `Ctrl+Space` 取消未上屏草稿並切換紅色 A 與原有中文或英文模式. 已安裝的舊版數學 DLC 可由整合安裝器補齊英文拼寫糾錯索引.
- 中文草稿末尾按一次 `Tab` 回到開頭. 再按一次移到已選文字末尾, 尚未選字時移到第一個音節末尾. 在已選文字和餘碼之間按 `Backspace` 可撤銷上一次選詞, 保留完整拼音. 在草稿中間補輸拼音後, 按 `Tab` 會向右移過一個音節.
- 在留痕模式下, `Shift+Del` 和 `Ctrl+Del` 都只處理目前反白中文詞的這個讀音. **墨芯**重設該讀音的學習, 再選時從第一次算起. **官方 Weasel** 停用該筆學習, 再選時恢復原次數並加一.
- 在草稿開頭輸入 `tT` 可暫停本次學習, 輸入 `fF` 還可忽略已有學習. 按 `Ctrl+Grave` 可為後續草稿切換模式. [學習模式](docs/manual/Manual.zh-TC.md#learning)
- 墨芯外觀自訂使用 `stellae.custom.yaml`, 官方 Weasel 使用 `weasel.custom.yaml`. 安裝器原樣遷移墨芯舊外觀檔案; 若新舊檔案內容不同, 先合併再升級.
- 升級保留用戶自訂與學習資料. 同名自訂遮蔽方案預設時, 依[使用說明](docs/PC.md)核對與合併.

[完整方案功能](schemes/docs/PC.md) | [可選詞彙與 DLC](schemes/docs/dlc-sources.md) | [構建](docs/BUILD.md) | [來源](docs/SOURCES.md) | [待辦](TODO.md)

前端、完整方案及官方 Weasel 適配版源碼均在本倉庫維護. 共用方案來源位於 `schemes/config/pc`, 官方適配版由同一來源生成. ARM64、實體鍵盤及各 Windows 宿主的完整驗收仍依已記錄的驗證範圍逐項進行.

原創程式、配置、測試及資產採 GPL-3.0-only, 原創說明文字採 CC BY-SA 4.0. 第三方元件保留原授權及通知, 見[來源與授權](THIRD_PARTY_NOTICES.md).
