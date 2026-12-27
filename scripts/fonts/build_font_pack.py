# SPDX-License-Identifier: GPL-3.0-only
"""Build the optional Stellae font ZIP. Only the packaging job downloads files."""
import argparse
import csv
import hashlib
from pathlib import Path
import shutil
import subprocess
import zipfile

CATALOG = Path(__file__).with_name("extra-fonts.tsv")


def fetch(url, path):
    if path.is_file():
        return
    temporary = path.with_suffix(path.suffix + ".part")
    subprocess.run(["curl", "-fsSL", "--retry", "3", "--proto", "=https", "--proto-redir", "=https",
                    "--max-time", "240", "-o", str(temporary), url], check=True)
    temporary.replace(path)


def source(row, folder):
    font = folder / row["file"]
    notice = folder / (row["id"] + "-LICENSE.txt")
    url = row["source"]
    if not font.exists() and url.endswith(".7z"):
        archive = folder / url.rsplit("/", 1)[1]
        fetch(url, archive)
        subprocess.run([shutil.which("7z") or "7z", "e", str(archive), font.name,
                        "-r", "-y", "-bso0", "-o" + str(folder)], check=True)
    elif not font.exists():
        fetch(url, font)
    fetch(row["license"], notice)
    for path, key in [(font, "sha256"), (notice, "license_sha256")]:
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != row[key]:
            raise ValueError("Unexpected upstream file " + path.name)
        yield ("OFL.txt" if path == notice else path.name), data


def build(folder, output):
    folder.mkdir(parents=True, exist_ok=True)
    output.parent.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(CATALOG.read_text("utf-8").splitlines(), delimiter="\t"))
    with zipfile.ZipFile(output, "w") as pack:
        def put(name, data):
            entry = zipfile.ZipInfo("stellae_fonts/" + name, (2026, 1, 1, 0, 0, 0))
            pack.writestr(entry, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)

        put("manifest.tsv", CATALOG.read_bytes().replace(b"\r\n", b"\n"))
        for row in rows:
            for name, data in source(row, folder):
                put(row["id"] + "/" + name, data)
    print(f"{output.name}: {len(rows)} optional families, {output.stat().st_size:,} bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    build(args.cache, args.output)
