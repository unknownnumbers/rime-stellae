# Corresponding sources

The frontend remains `0.17.4.61052`. The original frontend installer and complete corresponding source archive are pinned by `installer/bundle-inputs.json`, using the retained `v0.17.4.61052` release as fixed build inputs.

Current frontend, complete Stellae scheme and official Weasel profile sources are maintained in this repository. Common scheme inputs are in `schemes/config/pc`; `schemes/config/official-weasel` is derived from them. The scheme source records and original third-party notices are retained under [scheme sources](../schemes/docs/sources/README.md) and `schemes/licenses/`.

The integrated source archive includes the frontend base sources, current project source, the assembled x64 runtime source archive, exact scheme sources and the input manifest. The hash in `installer/bundle-inputs.json` identifies the original upstream download. Native upstream versions, patches, assets and hashes are recorded in `native/source-manifest.json`. Scheme dictionaries, models and optional vocabulary retain their pinned source records under `schemes/sources/`, `schemes/config/pc/` and `schemes/dlc/`.

The frontend patch builds the x64 server and deployer, the Win32 setup program and both TSF clients. The x86 client lets 32-bit applications use the same x64 service. The installed N01 x64 engine uses librime 1.19.0, librime-lua with Lua 5.4.9, Octagram and Predict. The N01 patch incorporates [librime's configuration cache synchronization](https://github.com/rime/librime/commit/f79a312a309fcc574db90f1821d4cfec81a35421) and retains editable lookup spans, per-reading resets, dynamic page sizes and transient bracket queries. The engine recipe pins its own plugins, Boost 1.92 headers and the upstream MSVC x64 dependencies. Historical R5 and Win32 backend recipes remain explicit validation inputs and are excluded from the default installer. Scheme version and package version are recorded separately from the frontend version. Original notices are retained in `licenses/`, `schemes/licenses/` and the payload license index.

[Build](BUILD.md) | [License summary](../THIRD_PARTY_NOTICES.md)
