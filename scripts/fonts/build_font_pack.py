# SPDX-License-Identifier: GPL-3.0-only
"""Build the optional Stellae font ZIP. Only the packaging job downloads files."""
import argparse
import csv
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

CATALOG = Path(__file__).with_name("extra-fonts.tsv")
MEMBERS = CATALOG.with_name("collection-members.tsv")


def fetch(url, path):
    if path.is_file():
        return
    temporary = path.with_suffix(path.suffix + ".part")
    subprocess.run(["curl", "-fsSL", "--retry", "3", "--proto", "=https", "--proto-redir", "=https",
                    "--max-time", "240", "-o", str(temporary), url], check=True)
    temporary.replace(path)


def prepare(rows, folder):
    # Each Sarasa archive contains all regions. Extract the requested faces in one pass.
    archives = {}
    for row in rows:
        if row["source"].endswith(".7z") and not (folder / row["file"]).exists():
            archives.setdefault(row["source"], []).append(row["file"])
    for url, files in archives.items():
        archive = folder / url.rsplit("/", 1)[1]
        fetch(url, archive)
        subprocess.run([shutil.which("7z") or "7z", "e", str(archive), *files,
                        "-r", "-y", "-bso0", "-o" + str(folder)], check=True)


def source(row, folder, notices):
    if row["id"] == "roman":
        local = CATALOG.parents[2] / "installer/script-fonts"
        for name, key in ((row["file"], "sha256"), ("GUST-FONT-LICENSE.txt", "license_sha256")):
            data = (local / name).read_bytes()
            if hashlib.sha256(data).hexdigest() != row[key]:
                raise ValueError("Unexpected Latin Modern file " + name)
            yield name, data
        yield "NOTICE.txt", (local / "NOTICE.txt").read_bytes()
        return
    font = folder / row["file"]
    notice = notices.setdefault(row["license"], folder / (row["id"] + "-LICENSE.txt"))
    if not row["source"].endswith(".7z"):
        fetch(row["source"], font)
    fetch(row["license"], notice)
    for path, key in [(font, "sha256"), (notice, "license_sha256")]:
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != row[key]:
            raise ValueError("Unexpected upstream file " + path.name)
        yield ("OFL.txt" if path == notice else path.name), data


def kai_files(row, dist):
    # Consume the independent Kai project output without renaming or rebuilding faces.
    for name, key in ((row["file"], "sha256"), ("OFL.txt", "license_sha256")):
        data = (dist / name).read_bytes()
        if hashlib.sha256(data).hexdigest() != row[key]:
            raise ValueError("Unexpected Stellae Kai file " + name)
        yield name, data
    for name in ("sources.tsv", "sc-forms.tsv", "region-forms.tsv", "Unicode-LICENSE.txt"):
        yield name, (dist / name).read_bytes()


def ttc_tool(folder):
    # This toolchain is only needed on a packaging cache miss.
    tools = folder / "tool"
    tools.mkdir(exist_ok=True)
    cli = tools / "node_modules/otb-ttc-bundle/bin/otb-ttc-bundle"
    if not cli.exists():
        npm = shutil.which("npm")
        if npm:
            subprocess.run([npm, "install", "--ignore-scripts", "--no-fund", "--no-audit",
                            "--prefix", str(tools), "otb-ttc-bundle@1.8.1"], check=True)
        else:
            (tools / "package.json").write_text('{"private":true,"dependencies":{"otb-ttc-bundle":"1.8.1"}}')
            subprocess.run([shutil.which("pnpm") or "pnpm", "install", "--ignore-scripts"], cwd=tools, check=True)
    return cli.resolve()


def build_kai(folder, version):
    # A clean packaging machine can use the pinned recipe until a standalone
    # Kai release is available. No font tooling runs in the installed IME.
    recipe = CATALOG.with_name("kai")
    working = folder / ("stellae-kai-" + version)
    out = working / "dist"
    if (out / "StellaeKai-Regular.ttc").is_file():
        return out
    cli = ttc_tool(folder)
    python = folder / "tool/python"
    if not (python / "fontTools").exists():
        subprocess.run([sys.executable, "-m", "pip", "install", "--target", str(python),
                        "--no-deps", "--only-binary=:all:", "fonttools==4.60.1"], check=True)
    (working / "licenses").mkdir(parents=True, exist_ok=True)
    for file in ("build.py", "OFL.txt", "sources.tsv", "sc-forms.tsv", "region-forms.tsv", "licenses/Unicode-LICENSE.txt"):
        shutil.copyfile(recipe / file, working / file)
    subprocess.run([sys.executable, str(working / "build.py"), "--fetch", "--tool", str(cli)],
                   env=dict(os.environ, PYTHONPATH=str(python.resolve())), check=True)
    return out


def build_collection(group, folder, output):
    cli = ttc_tool(folder)
    with tempfile.TemporaryDirectory(dir=folder) as work:
        inputs = [folder / row["file"] for row in group]
        temp = Path(work) / output.name
        subprocess.run(["node", "--max-old-space-size=5500", str(cli), "-x", "-o", str(temp),
                        *map(str, inputs)], check=True)
        temp.replace(output)


def build(folder, output, kai_dist=None):
    folder.mkdir(parents=True, exist_ok=True)
    output.parent.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(CATALOG.read_text("utf-8").splitlines(), delimiter="\t"))
    members = list(csv.DictReader(MEMBERS.read_text("utf-8").splitlines(), delimiter="\t"))
    if kai_dist is None:
        kai = next(row for row in rows if row["id"] == "stellae-kai")
        local = CATALOG.resolve().parents[3] / "Stellae-Kai" / "dist"
        kai_dist = local if (local / kai["file"]).is_file() else build_kai(folder, kai["version"])
    # Old WenKai registrations are kept for migration only.
    included = {r["id"] for r in rows}
    members = [m for m in members if m["collection"] in included]
    prepare(members, folder)
    notices = {}
    with zipfile.ZipFile(output, "w") as pack:
        def put(name, data):
            entry = zipfile.ZipInfo("stellae_fonts/" + name, (2026, 1, 1, 0, 0, 0))
            pack.writestr(entry, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)

        for manifest in (CATALOG, MEMBERS):
            name = "manifest.tsv" if manifest == CATALOG else manifest.name
            data = manifest.read_text("utf-8").splitlines()
            if manifest == MEMBERS:
                data = data[:1] + [line for line in data[1:] if line.split("\t")[-1] in included]
            put(name, ("\n".join(data) + "\n").encode("utf-8"))
        for row in rows:
            prefix = row["id"] + "/"
            group = [m for m in members if m["collection"] == row["id"]]
            if not group:
                files = kai_files(row, kai_dist) if row["id"] == "stellae-kai" else source(row, folder, notices)
                for name, data in files:
                    put(prefix + name, data)
                continue
            licenses = []
            for member in group:
                for name, data in source(member, folder, notices):
                    if name == "OFL.txt" and data not in licenses:
                        licenses.append(data)
            notice = b"\n\n".join(licenses)
            if hashlib.sha256(notice).hexdigest() != row["license_sha256"]:
                raise ValueError("Unexpected collection license " + row["family"])
            put(prefix + "OFL.txt", notice)
            target = folder / row["file"]
            if not target.exists():
                build_collection(group, folder, target)
            data = target.read_bytes()
            if hashlib.sha256(data).hexdigest() != row["sha256"]:
                raise ValueError("Unexpected collection " + target.name)
            put(prefix + target.name, data)
    print(f"{output.name}: {len(rows)} optional families, {output.stat().st_size:,} bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--kai-dist", type=Path, help="Stellae-Kai build output (default: adjacent checkout)")
    args = parser.parse_args()
    build(args.cache, args.output, args.kai_dist)
