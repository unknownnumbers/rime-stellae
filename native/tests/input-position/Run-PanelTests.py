# SPDX-License-Identifier: GPL-3.0-only
"""Compile the actual panel helpers and hot paths with deterministic inputs."""
import argparse
from pathlib import Path
import subprocess


def section(source, start, stop):
    first = source.index(start)
    return source[first:source.index(stop, first)]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--compiler", default="cl.exe")
    args = parser.parse_args()
    work = args.output.resolve()
    work.mkdir(parents=True, exist_ok=True)
    root = args.source_root.resolve()
    panel = (root / "WeaselUI/WeaselPanel.cpp").read_text("utf-8-sig")
    ipc = (root / "include/WeaselIPCData.h").read_text("utf-8-sig")
    server = (root / "RimeWithWeasel/RimeWithWeasel.cpp").read_text("utf-8-sig")
    tsf = (root / "WeaselTSF/Composition.cpp").read_text("utf-8-sig")

    # Count constructed Text copies while retaining the production comparison
    # methods. A control copy ensures that the instrumentation actually runs.
    data = section(ipc, "enum TextAttributeType", "// for icon type in tip")
    data = data.replace("struct Text {", """struct Text {
  inline static int copies = 0;
  Text(const Text& t) : str(t.str), attributes(t.attributes) { ++copies; }
  Text& operator=(const Text&) = default;""")
    (work / "candidate-data.inc").write_text(data, encoding="utf-8")
    (work / "bitmap.inc").write_text(
        section(panel, "class PanelBitmap {", "void WeaselPanel::_CaptureRect"),
        encoding="utf-8")
    (work / "present.inc").write_text(
        section(tsf, "HRESULT WeaselTSF::_SetCompositionPosition(", "/* Inline Preedit */"),
        encoding="utf-8")
    respond = server[server.index("bool RimeWithWeaselHandler::_Respond("):]
    (work / "response.inc").write_text(
        section(respond, "  RIME_STRUCT(RimeContext, ctx);", "  const bool include_style"),
        encoding="utf-8")

    fixture = Path(__file__).with_name("PanelTests.cpp").resolve()
    presenter = fixture.with_name("PresenterTests.cpp")
    exe = work / "panel-tests.exe"
    includes = [work, root / "WeaselUI"]
    if Path(args.compiler).stem.lower() in ("cl", "clang-cl"):
        command = [args.compiler, "/nologo", "/EHsc", "/std:c++17", "/utf-8"]
        command += ["/I" + str(path) for path in includes]
        command += [str(fixture), str(presenter), "/Fe" + str(exe),
                    "user32.lib", "gdi32.lib", "ole32.lib", "d2d1.lib"]
    else:
        command = [args.compiler] + (["c++"] if Path(args.compiler).stem.lower() == "zig" else [])
        command += ["-std=c++17"] + ["-I" + str(path) for path in includes]
        command += [str(fixture), str(presenter), "-o", str(exe), "-luser32", "-lgdi32",
                    "-lole32", "-ld2d1", "-ld3d11", "-ldxgi", "-ldcomp"]
    subprocess.run(command, cwd=work, check=True)
    subprocess.run([str(exe)], cwd=work, check=True, timeout=30)


if __name__ == "__main__":
    main()
