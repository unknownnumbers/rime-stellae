# Rime Stellae

> This project is created through human-AI collaboration. Some AI-proposed content may not yet have been reviewed by a human. Please excuse any errors or omissions.

[English (en)](README.en.md) | [Traditional Chinese (zh-TC)](README.md) | [Simplified Chinese (zh-SC)](README.zh-SC.md)

**[User guide](docs/manual/Manual.en.md)**

Stellae provides a Windows Rime frontend and input schemes. The frontend handles TSF input, the candidate interface, scheme deployment and configuration; the schemes support Chinese, English, Japanese and character lookup. Install the frontend with the complete scheme, or use the standalone scheme ZIP with official Weasel. Optional DLC modules add math, physics, computing and poetry vocabulary.

## Installation and use

- [Stellae Standard](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-standard-installer.exe). Includes the complete scheme, three default fonts, five offline dictionary packs and seven optional fonts.
- [Stellae Mini](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-2026.12.29.1-mini-installer.exe). Includes the same frontend, complete scheme and three default fonts.
- [Offline font pack](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.29.1/stellae-dlc-fonts-2026.12.29.1.zip). Add it to Mini as needed. Standard already includes it.
- [Complete Stellae scheme ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-schemes.zip), for an existing Stellae installation. To update the candidate window, run the installer.
- [Official Weasel 0.18.0 scheme ZIP](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.27.1/stellae-2026.12.27.1-official-weasel-schemes.zip), with [installation and merge instructions](schemes/docs/official-weasel.md).
- Poetry DLC downloads. [poetry_mini (Selected and frequently quoted verse)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_mini-2026.12.08.2.zip) | [poetry_standard (Full historical verse catalog)](https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.12.08.2/stellae-dlc-poetry_standard-2026.12.08.2.zip)
- Supports 64-bit Windows, with compatibility clients for 32-bit applications.
- The frontend is version `0.17.4.61052`. The published installer is version `2026.12.29.1` and includes the `2026.12.27.1` base scheme.

**Settings and input**

- Open **Stellae Settings** from Start. The Windows group defaults to `zh-HK`, output to Simplified Chinese and glyphs to `SC`. Each setting is independent. Preview the same text in `SC`, `TC`, `HK`, `JP` and `KR`.
- In **Dictionary packs**, check the packs you want and choose **Apply changes**. Mini accepts local ZIPs. Uncheck a pack to remove it.
- Both schemes give `墨芯` a higher initial weight. Type `moxin` on a fresh profile to find it on the first page.
- Stellae uses TSF for both 32-bit and 64-bit apps. The installer offers Noto Sans CJK Regular, Noto Sans and Latin Modern Math. Chinese shows five candidates across and English shows six down. [Candidate font guide](docs/PC.md#候選窗字體)
- The bundled scheme uses a blue En status icon for English mode.
- `Ctrl+Space` cancels the pending draft and switches between red A and the preceding Chinese or English mode. The integrated installer can add the English spelling correction index to an existing older math DLC.
- At the end of a Chinese draft, press `Tab` once to go to the start. Press it again to reach the end of your selection or the first syllable. At the selection boundary, `Backspace` restores the pinyin for the last selection. After inserting pinyin in the middle of a draft, press `Tab` to move one syllable into the remaining text.
- With learning on, `Shift+Del` and `Ctrl+Del` both act on the highlighted Chinese word at its current reading. **Stellae** resets that reading. Selecting it again counts as the first use. **Official Weasel** disables the learned entry and restores its previous count plus one on reselection.
- Use `tT` for one draft without saving new learning, or `fF` to also ignore previous learning. Press `Ctrl+Grave` to change the mode for future drafts. [Learning modes](docs/manual/Manual.en.md#learning)
- Stellae appearance overrides use `stellae.custom.yaml`; official Weasel keeps `weasel.custom.yaml`. The installer migrates the previous Stellae file without rewriting its contents. Merge differing old and new files before upgrading.
- Upgrades preserve user customization and learning. Check and merge conflicting custom files using the [user guide](docs/PC.md).

[Complete scheme features](schemes/docs/PC.md) | [Optional vocabulary and DLC](schemes/docs/dlc-sources.md) | [Build](docs/BUILD.md) | [Sources](docs/SOURCES.md) | [TODO](TODO.md)

Frontend, complete scheme and official Weasel profile sources are maintained in this repository. The common scheme source is `schemes/config/pc`; the official profile is derived from it. ARM64, physical-keyboard acceptance and complete Windows-host coverage remain subject to the recorded validation scope.

Original code, configuration, tests and assets use GPL-3.0-only. Original explanatory prose uses CC BY-SA 4.0. Third-party components retain their original licenses and notices; see [sources and licensing](THIRD_PARTY_NOTICES.md).
