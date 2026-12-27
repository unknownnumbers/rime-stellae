# 墨芯使用說明

## 安裝

從[墨芯發布頁](https://github.com/unknownnumbers/rime-stellae/releases/latest)選擇同一版本的所需檔案, 以下 `VERSION` 代表發布版本:

- `stellae-VERSION-standard-installer.exe` 內含前端、完整方案、三項預設字型、五個詞庫壓縮檔及六款可選字型. 可選項目預設不勾選, 安裝後也能在設定中心選用.
- `stellae-VERSION-mini-installer.exe` 內含相同的前端、完整方案及三項預設字型.
- `stellae-dlc-fonts-VERSION.zip` 是獨立字型包. 與同版 Mini 安裝程式放在同一資料夾可在安裝時選擇, 也可在 **外觀與字型 > 字型管理** 開啟 ZIP.
- `stellae-VERSION-schemes.zip`: 完整方案, 用於已有的墨芯安裝.
- `stellae-VERSION-official-weasel-schemes.zip`: 官方 Weasel 用的墨芯方案, 依[手動安裝與合併說明](../schemes/docs/official-weasel.md)使用.
- `stellae-VERSION-source.zip`: 對應的前端、引擎與方案來源.

前端版本為 `0.17.4.61052`, 整合安裝包使用 x64 服務與引擎, 並提供 32-bit 應用所需的 TSF 客戶端. 兩種應用共用同一服務. 此版只提供 TSF, 已移除舊式 .ime 模組和獨立 Win32 後端. 官方 Weasel 方案 ZIP 使用官方前端與引擎, 不需要替換 DLL.

從 **墨芯設定中心** 開啟 [輸入偏好](manual/Manual.zh-TC.md#preferences) 可隨時切換 Windows 分組、預設輸出和候選字形. 例如, 在法語分組內仍可用繁體輸出和 HK 字形.

整合包附完整墨芯方案. 新裝預設 SC 輸出, 中文橫排 5 項、英文直排 6 項, 保留 TC/SC 切換. 中文、英文、日語、固定音節、查字與工具見[完整方案說明](../schemes/docs/PC.md); 官方 Weasel 的設定與能力見[官方適配版說明](../schemes/docs/official-weasel.md).

## 更新與詞彙模組

升級保留用戶自訂和學習資料. 自訂檔案可能覆蓋新版共享預設, 請按衝突報告對照合併. 共享資源依安裝清單更新及卸載, 未知或已修改檔案保留.

在 **墨芯設定中心 > 詞庫擴充** 可直接選用 Standard 隨附的詞庫. Mini 可先選擇 ZIP. 勾選數學、物理、電腦或詩詞詞庫, 然後按 **套用變更**. 取消勾選可移除. 要加入其他方案, 將檔案放入使用者資料夾後重新部署. 詳見[詞庫擴充](manual/Manual.zh-TC.md#dlc).

## 候選窗字體

在 Windows 10 1607 或更新版本, 安裝墨芯時可勾選 Noto Sans CJK Regular、Latin Modern Roman 10 和 Latin Modern Math. 三項預設勾選, 離線安裝至目前 Windows 使用者的字型庫. 已有字型可直接使用, 取消勾選會略過安裝. 新裝預選 zh-HK 分組、簡體輸出和 SC 字形. 三項可分別修改. 可另外將 Jigmo2/3 罕字後備字體安裝到 Windows.

在 **墨芯設定中心 > 輸入偏好** 可即時預覽 SC、TC、HK、JP、KR 字形. 在 **外觀與字型 > 字型與配色** 可單獨指定候選字、序號和註釋字型, 個人設定優先. 單獨修改字體會重新載入候選窗外觀並保留草稿. 升級保留字體選擇.

[構建](BUILD.md) | [來源](SOURCES.md) | [授權](../THIRD_PARTY_NOTICES.md)
