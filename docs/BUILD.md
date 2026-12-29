# Build

Frontend, engines and input schemes are maintained in this repository. Fixed public upstream sources, patches and SDK inputs are recorded in `native/source-manifest.json`. Common scheme inputs are in `schemes/config/pc`, with the official Weasel profile generated from the same source. Product defaults are grouped under `stellae/`, Lua logic under language and function directories, and generated Lua indexes under `lua/data/`. See [source layout and migration](../schemes/docs/STRUCTURE.md). Run the following source checks from the repository root with Python 3.12 and PowerShell 7.2 or newer:

```powershell
python -m pip install PyYAML==6.0.2
python licenses/build_index.py --check
python scripts/verify_release.py --require-yaml
python -m unittest discover -s native/tests/package -p 'test_*.py'
./scripts/native/Test-Inventory.ps1
```

The integrated package recipe is `scripts/package/Build-Bundle.ps1`. It runs on a disposable Windows CI runner, verifies `installer/bundle-inputs.json`, extracts the pinned frontend and shared resources, builds the complete Stellae scheme from `schemes/`, indexes the actual payload and builds the NSIS installer. The same scheme source also produces the standalone Stellae and official Weasel ZIPs. See the [scheme build guide](../schemes/docs/BUILD.md) for profile derivation, public data and optional DLC.

For a small release, use the default `auto` scope. Before committing a reviewed snapshot, run `python scripts/verify_release.py --write-manifest --date YYYY-MM-DD` and inspect the diff. This updates local patch and test records, selected frontend file hashes, the license index and the release manifest. A changed frontend patch first needs the file index from the patched sources. The command leaves external source pins alone. CI checks the local records before starting compilers.

Run `.github/workflows/bundle.yml` through its `workflow_dispatch` entry to build the integrated installer. The default package requires x64 Windows and has one x64 N01 engine, one server and one deployer. The x86 and x64 TSF clients connect to that service. The Win32 build also produces StellaeSetup.exe. The bundle excludes both legacy .ime images from its historical base. The package contains no independent Win32 server, deployer or engine.

The workflow uses pinned librime C API headers and published engine export tables. `installer/bundle-inputs.json` declares `nativeEngines.x64`, `nativeFrontend.clientOnlyArchitectures` and `nativeFrontend.tsfOnly`. Source preparation, binary staging, provenance checks, NSIS input selection and final installer extraction all check the same architecture roles. The x64 N01 runtime uses librime 1.19.0 and Boost 1.92.0. Use the MSVC x64 environment on `windows-latest` for this engine so its standard library matches the upstream binary dependencies. The frontend and R5 builds still use the VS 2022 image. The Lua binding performs incremental collection during input. The service also requests a collection after releasing one session or a batch of sessions.

Use `bundleVersion` in `installer/bundle-inputs.json` for `stellae-VERSION-standard-installer.exe`, `stellae-VERSION-mini-installer.exe`, `stellae-dlc-fonts-VERSION.zip` and `stellae-VERSION-source.zip`. Both installers share the same program files. If the schemes are unchanged, keep `schemes.version` and link to the existing standalone archives. The installer still packages the base scheme from the release commit. The source archive includes the frontend patch, original frontend sources, assembled engine sources, scheme sources and fixed input records.

Validation checks both client architectures, source and image hashes, the extracted installer, fresh installation, installed-profile readiness and upgrades. A controlled 32-bit COM host exercises TSF callbacks and real IPC against the single x64 N01 service. Installed-profile tests exercise that engine. Upgrade checks cover synthetic learning, custom configuration, DLC and the former flat source layout. The appearance test checks that the rendered font changes while the same draft and session remain active. `native/tests/installer/Test-FontInstallerE2E.ps1` additionally accepts a previous font installer for migration testing.

The official Weasel job first checks the extracted engine with an empty prebuilt cache. A separate test on the same disposable runner installs the pinned Weasel 0.18.0 package, copies the published ZIP layout over the initial stock profile, and invokes the installed deployer once. It checks the first server session, including the font, three palette colors and synthetic commits, without selecting a schema. The report records the adapter archive hash. This test does not use a physical keyboard or capture the screen.

The x64 and x86 jobs run the candidate panel regression tests on the patched checkout. From a Visual Studio Developer PowerShell, run `python native/tests/input-position/Run-PanelTests.py --source-root PATH_TO_PATCHED_WEASEL --output out/panel-tests`. The fixture counts text copies, checks preview and archive consistency, simulates owner replacement during positioning and varies the work area and DPI. Its GDI loop uses real memory DCs with synthetic pixels. A hidden DirectComposition popup checks foreground pixels, premultiplied opacity, resizing and target recreation. Physical mixed-DPI monitor and keyboard checks remain separate.

The long-lived server popup uses a DirectComposition swap chain with a WARP device. GDI+ draws the existing theme geometry into BGRA memory, then DirectWrite draws the glyphs. If the device or presentation fails, the same frame is submitted to a layered window. The TSF popup in each application uses the Direct2D software DC so the application does not need a per-popup Direct3D device.

Both architectures run the pipe deadline and dialog DPI tests. A separate Windows installation job selects French (France) with traditional output and Hong Kong glyphs, changes each setting separately, checks the installed dialog, then imports, lists, exports, backs up and restores a test dictionary.

The SC appearance job checks successful composited presentation. The TC job injects a failed presentation into the observer to test the layered fallback on the same composition. Only the isolated test binary contains this injection.

`scripts/native/Prepare-Sources.ps1` creates a fresh upstream checkout and applies the selected frontend or engine patches. `Build-FrontendOverlay.ps1`, `Build-Engine.ps1` and `scripts/package/Build-Bundle.ps1` are the matching build entry points used by the workflow. Their inputs and outputs belong in fresh build directories.

`Build-FrontendOverlay.ps1 -Architecture x86` builds compatibility clients by default. Historical dual-runtime validation remains available only through the opt-in `native.yml` workflow and the explicit `-LegacyDualRuntime` recipes. Those retained R5 fixtures describe earlier releases, rather than the default package.

The integrated installer also builds the x64 candidate reader from `native/brackets/BracketLookup.cpp` and the headers in the matching N01 source archive. It installs the module under `data/lua/ui/`. The common Stellae scheme ZIP uses the reader from the matching installer. Official Weasel retains its native bracket bindings and has no dependency on this module.

`schemes/scripts/schemes/Prepare-ValidationEngines.ps1` prepares x64 runtimes by default. Its `-LegacyWin32` switch explicitly selects the historical Win32 fixture. The integrated workflow uses `-Source official` for official-profile validation and the freshly built N01 artifact for Stellae validation. Only runtime and shared-data members are extracted; server and deployer images are excluded from this validation input.

The installer updates shared files according to recorded ownership. `installer/migrations/source-layout.json` identifies byte-exact former public YAML/Lua copies in an existing user profile. Unchanged copies can be retired so the current shared profile supplies the new layout. Modified custom files stay in place and are reported in `scheme-status.json`. If a previous Lua entrypoint or module was modified, the previous Lua source group is retained until it is merged. Unknown files, DLC and learning databases are outside that source migration. See the [merge guide](../schemes/docs/STRUCTURE.md).

Source snapshots and pinned upstream inputs belong in the repository. Derived profiles and package archives are rebuildable outputs. Rime's `build/` directory is a runtime cache; custom files, DLC and learning databases in the user profile are personal data. Build and package scripts read explicit source inputs and fresh output directories, without importing an installed profile.

After a reviewed source change, update the file license index with `python licenses/build_index.py`, then record the source snapshot with `python scripts/verify_release.py --write-manifest --date YYYY-MM-DD`. Installer and scheme archives must be built from the same reviewed source commit.

[Source inputs](SOURCES.md) | [User guide](PC.md)

## Release and test checks

Use `release/stellae-*` for a patch. The default `auto` mode compares the complete release against the latest published GitHub release tag, including deletions and renames. A missing or unrelated base stops selection. Check the tag or select `full` explicitly. For a major release, push `release/stellae-major-*` or run **Build and validate Stellae** with `scope=full`. Dates and version increments alone do not select the full suite.

Push daily changes to `ci/settings-*` or `ci/schemes-*`. These branches compare both ends of the push, using the common ancestor with `main` on the first push. The job summary reports the comparison base, selected checks and any reused installer. Every run checks routing, test syntax and exact spelling.

| Changed inputs in auto mode | Additional work |
| --- | --- |
| Documentation, workflow routing, spelling fixtures or generated inventories alone | Quick checks only |
| Shared configuration, word weights, profile builder or shared probes | Both scheme ZIPs and checks on N01 and stock Weasel 0.18.0 |
| Official profile only | Official ZIP, derivation and fresh Weasel installation |
| Base dictionary sources or optional vocabulary modules | Rebuild the affected data group. Module archives are independent of the base dictionary rebuild |
| Package, data, fixture or installed test scripts | The corresponding suite. Installed tests reuse a matching successful build from the same branch when available |
| Settings or fonts | Installer build and relevant settings, input or appearance checks |
| Migration rules | Migration checks and one pinned predecessor upgrade |
| Installer lifecycle | Installation, upgrade and uninstall checks |
| Frontend or engine | Native build and applicable frontend, engine and compatibility checks |

Bump `bundleVersion` alone for an installer release when the two standalone schemes are unchanged. Keep `schemes.version` at their published release. For a combined release, bump both values in `installer/bundle-inputs.json`. A shared dictionary correction checks both profiles and uses the selected N01 engine once for Stellae. Both installers share one program payload.

The planner compares component inputs with the latest published ancestor. It can reuse each of the frontend, N01, the settings center and the candidate reader independently. Engine changes rebuild the reader. Live render checks need an instrumented frontend. The vocabulary archives and font archive have separate inputs. Unchanged archives come directly from the release, with only the outer filenames updated. The workflow records the package revision in `sourceRef`, the published source in `nativeBase` where applicable, and each original build revision in `nativeBuildRefs`.

After packaging, the lifecycle test runs on its own Windows runner alongside the selected settings, input, appearance and upgrade tests. For a transient failure rerun just the failed job. Push a test-only fix to the same branch to use matching unexpired inputs. A retry validates the original installer revision. Keep the original job results for all other selected checks, and check `installer-lifecycle-validation` whenever lifecycle testing is selected.

The full suite includes both schemes, native checks, installed tests, all supported upgrade paths, base data and optional vocabulary archives. To rebuild vocabulary separately, run **Build Stellae vocabulary modules** and select the required groups. Wait for all selected jobs to pass before publishing. A targeted package report records its scope separately from installer lifecycle results. These workflows only produce artifacts.

Run the quick checks locally from the repository root with Python and PowerShell 7.

```powershell
python -m unittest discover -s scripts/ci
pwsh -NoProfile -File ./scripts/ci/Test-Scripts.ps1
```

## Rebuild a historical release

Download the corresponding source ZIP and `SHA256SUMS.txt` from the same [release](https://github.com/unknownnumbers/rime-stellae/releases). The original filenames still identify each version. The current checksum file covers the downloadable ZIP. Build provenance records the inputs used when the installer was first compiled.

In `v2026.11.16`, each server source ZIP also contains a `SOURCE-SHA256SUMS.txt` for its current contents. The bundled `validation.json` records the original CI run. To rebuild that release, its workflow runs `Build-ServerNotification.ps1` for each architecture and passes the newly compiled server, assembled source and matching validation record to the installer build together.

For 61052 and the dated installer releases through `v2026.12.08.2`, start with the original release tag and apply its [rebuild patch](rebuild). The following PowerShell example creates a separate checkout. Run it from a current clone of this repository and set `$tag` to the release to rebuild.

```powershell
$tag = 'v2026.11.16'
$patch = (Resolve-Path "docs/rebuild/$tag.patch").Path
$checkout = "../stellae-$tag"
git worktree add -b "rebuild/$tag" $checkout $tag
git -C $checkout apply --index $patch
git -C $checkout commit -m "Use the published frontend sources for $tag"
```

Push the rebuild branch to your fork and run the workflow on that branch. Use `native.yml` for `v0.17.4.61052` and `bundle.yml` for the dated releases. The workflow takes the committed tree as its source revision. The 61052 frontend source ZIP has SHA-256 `d633935a7ed2e6f02b9383662c6ba638c51ceae13790c694b15fd78facb240e9`.



Stellae uses the frontend configuration ID `stellae`. Its base appearance file is `stellae.yaml`, and native levers reads and saves user overrides in `stellae.custom.yaml`. The official Weasel scheme adapter retains its native `weasel` ID and `weasel.custom.yaml`. Installer preflight checks the previous Stellae appearance file before replacing the frontend; migration preserves its contents and requires a manual merge when old and new files differ.


## Live appearance previews

The settings dialog and candidate window share the style reader, DirectWrite font handling and panel painter. The settings samples show a horizontal Chinese lookup and a vertical Japanese reading. The samples render inside the dialog without opening an input session. Choosing a theme, color or font leaves the live draft alone until the user selects OK.

The appearance job prints just the disposable settings window. It checks the pixels of both samples for six bundled palettes and a custom palette, changes each font size, restores the original appearance and cancels without changing configuration files. It then applies changes to a running composition and checks the rendered frame and the final committed candidate.

The PNG files in `schemes/config/pc/preview` illustrate the manuals and support older clients. The current settings dialog renders its samples directly.

To regenerate these assets on Windows, use Pillow 13.0.0, the pinned Noto Sans CJK 2.004 Regular collection, and Microsoft YaHei from Windows:

```powershell
python scripts/fonts/Generate-ThemePreview.py --theme schemes/config/pc/stellae/appearance.yaml --collection PATH_TO_NotoSansCJK-Regular.ttc --default-font C:/Windows/Fonts/msyh.ttc --output-directory schemes/config/pc/preview
```

The generator checks the collection hash and each face name. Only the rendered PNG files are included in the scheme.
