"""Build Stellae Kai Regular from pinned TrueType sources. Network use is opt-in."""
import argparse
import csv
import hashlib
import json
import shutil
import struct
import subprocess
from collections import Counter
from copy import deepcopy
from pathlib import Path

from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parent
SRC, BUILD, DIST = (ROOT / p for p in ("sources", "build", "dist"))
SOURCES = list(csv.DictReader((ROOT / "sources.tsv").read_text("utf-8").splitlines(), delimiter="\t"))
FILE = "StellaeKai-Regular.ttc"
VERSION = "0.102"
# Only missing characters visit this list. Prefer KR for Hangul and JP for kana.
ORDER = {
    "SC": ("HK", "TC", "JP", "KR"),
    "TC": ("HK", "SC", "JP", "KR"),
    "HK": ("TC", "SC", "JP", "KR"),
    "JP": ("KR", "HK", "TC", "SC"),
    "KR": ("JP", "HK", "TC", "SC"),
}


def inputs(fetch):
    SRC.mkdir(exist_ok=True)
    paths = {}
    for row in SOURCES:
        file = SRC / row["file"]
        if not file.is_file():
            if not fetch:
                raise SystemExit(f"Missing {file.name}. Supply it in sources/ or use --fetch.")
            part = file.with_suffix(".part")
            subprocess.run(["curl", "-fsSL", "--proto", "=https", "--proto-redir", "=https",
                            "--retry", "2", "--max-time", "180", "-o", str(part), row["url"]], check=True)
        else:
            part = file
        if hashlib.sha256(part.read_bytes()).hexdigest() != row["sha256"]:
            raise ValueError(f"Unexpected input: {file.name}")
        if part != file:
            part.replace(file)
        paths[row["code"]] = file
    return paths


def public(cp):
    return cp >= 32 and not (0x7f <= cp <= 0x9f or 0xe000 <= cp <= 0xf8ff or cp >= 0xf0000)


def ideograph(cp):
    return 0x3400 <= cp <= 0x9fff or 0xf900 <= cp <= 0xfaff or 0x20000 <= cp <= 0x3347f


def read_forms():
    forms = {code: set() for code in ("TC", "HK", "KR")}
    for line in (ROOT / "sc-forms.tsv").read_text("utf-8").splitlines():
        if not line or line.startswith("#"):
            continue
        regions, chars = line.split("\t")
        for code in regions.split(","):
            forms[code].update(map(ord, chars))
    return forms


SC_FORMS = read_forms()


def read_regions():
    faces = {code: {} for code in ORDER}
    for line in (ROOT / "region-forms.tsv").read_text("utf-8").splitlines():
        if line and not line.startswith("#"):
            target, source, chars = line.split("\t")
            faces[target].update(dict.fromkeys(map(ord, chars), source))
    return faces


REGION_FORMS = read_regions()


def outline(glyphs, name):
    pen = DecomposingRecordingPen(glyphs)
    glyphs[name].draw(pen)
    return pen.value


def baseline_source(code, cp, maps):
    # Shape selection never changes the character or the user's output script.
    if code in SC_FORMS and cp in SC_FORMS[code] and cp in maps["SC"]:
        return "SC"
    if cp in maps[code]:
        return code
    if 0xac00 <= cp <= 0xd7a3 or 0x1100 <= cp <= 0x11ff or 0x3130 <= cp <= 0x318f:
        if cp in maps["KR"]:
            return "KR"
    if 0x3040 <= cp <= 0x30ff or 0x31f0 <= cp <= 0x31ff or 0xff61 <= cp <= 0xff9f:
        if cp in maps["JP"]:
            return "JP"
    return next(other for other in ORDER[code] if cp in maps[other])


def source_for(code, cp, maps):
    return REGION_FORMS[code].get(cp) or baseline_source(code, cp, maps)


def add_glyph(face, donor, code, name):
    # Copy composite dependencies with their source IDs even when a local homograph exists.
    alias = code + "." + name
    if alias in face["glyf"].glyphs:
        return alias
    glyph = donor["glyf"].glyphs[name]
    if glyph.isComposite():
        glyph = deepcopy(donor["glyf"][name])
        for part in glyph.components:
            part.glyphName = add_glyph(face, donor, code, part.glyphName)
    face["glyf"][alias] = glyph
    for tag in ("hmtx", "vmtx"):
        face[tag][alias] = donor[tag][name]
    return alias


def complete(face, code, donors, maps, coverage):
    chosen = Counter()
    mapping = dict(maps[code])
    overrides = []
    # Assign a separate glyph only when the native shape differs. Other codes
    # and explicit variation sequences can still reference the original glyph.
    priorities = SC_FORMS.get(code, set()) | REGION_FORMS[code].keys()
    if priorities:
        native = donors[code].getGlyphSet()
        glyphs = {region: font.getGlyphSet() for region, font in donors.items()}
        for cp in sorted(priorities & mapping.keys()):
            source = source_for(code, cp, maps)
            if source == code:
                continue
            name = maps[source][cp]
            if outline(native, mapping[cp]) == outline(glyphs[source], name):
                continue
            mapping[cp] = add_glyph(face, donors[source], source, name)
            overrides.append(cp)
    for cp in sorted(coverage - mapping.keys()):
        source = source_for(code, cp, maps)
        mapping[cp] = add_glyph(face, donors[source], source, maps[source][cp])
        chosen[source] += 1
    face.setGlyphOrder(face["glyf"].glyphOrder)
    # Retain the base face's format 14 variation sequences and local substitutions.
    for table in face["cmap"].tables:
        if table.isUnicode() and table.format in (4, 12):
            table.cmap = mapping if table.format == 12 else {c: g for c, g in mapping.items() if c < 65535}
    return dict(chosen), len(overrides)


def metrics(face):
    h, v, os2 = face["hhea"], face["vhea"], face["OS/2"]
    h.ascent, h.descent, h.lineGap = 928, -256, 0
    v.ascent, v.descent, v.lineGap = 500, -500, 0
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = 928, -256, 0
    os2.usWinAscent, os2.usWinDescent = 1102, 304
    os2.usWeightClass, os2.panose.bWeight, os2.fsSelection = 400, 5, 0xc0
    os2.recalcUnicodeRanges(face)
    os2.recalcCodePageRanges(face)
    face["head"].macStyle = 0
    # Align all full-width Han glyphs on a 1 em grid without translating any outlines.
    hm, vm = face["hmtx"].metrics, face["vmtx"].metrics
    glyphs = face["glyf"].glyphs
    for cp, name in face.getBestCmap().items():
        if not ideograph(cp):
            continue
        glyph = glyphs[name]
        top = struct.unpack_from(">h", glyph.data, 8)[0] if hasattr(glyph, "data") else glyph.yMax
        hm[name] = 1000, hm[name][1]
        vm[name] = 1000, 880 - top

def name_face(face, code):
    family = "Stellae Kai " + code
    ps = "StellaeKai" + code + "-Regular"
    notices = (ROOT / "OFL.txt").read_text("utf-8").split("This Font Software")[0].strip()
    table = face["name"]
    # Keep the original designer/trademark records and feature names.
    table.names[:] = [n for n in table.names if n.nameID in (7, 9, 12) or n.nameID >= 256]
    values = {
        0: notices, 1: family, 2: "Regular", 3: f"{VERSION};STKA;{ps}",
        4: family + " Regular", 5: "Version " + VERSION, 6: ps,
        8: "Stellae-Kai project", 10: "Stellae Kai. The upstream fonts and their notices are listed in OFL.txt.",
        13: "Licensed under the SIL Open Font License, Version 1.1. See OFL.txt.",
        14: "https://openfontlicense.org/", 16: family, 17: "Regular"
    }
    for key, value in values.items():
        table.setName(value, key, 3, 1, 0x409)
    face["head"].fontRevision = float(VERSION)
    face["OS/2"].achVendID = "STKA"
    face["post"].formatType = 3.0
    if "DSIG" in face:
        del face["DSIG"]


def build(fetch, tool):
    paths = inputs(fetch)
    BUILD.mkdir(exist_ok=True)
    DIST.mkdir(exist_ok=True)
    donors = {k: TTFont(p, lazy=True) for k, p in paths.items()}
    if any(f["head"].unitsPerEm != 1000 for f in donors.values()):
        raise ValueError("The source units per em must agree.")
    maps = {k: f.getBestCmap() for k, f in donors.items()}
    coverage = {c for m in maps.values() for c in m if public(c)}
    report = {}
    faces = []
    for code, path in paths.items():
        output = BUILD / f"StellaeKai{code}-Regular.ttf"
        with TTFont(path, recalcTimestamp=False, recalcBBoxes=False, lazy=True) as face:
            additions, replaced = complete(face, code, donors, maps, coverage)
            metrics(face)
            name_face(face, code)
            face.save(output)
            report[code] = dict(original=len(maps[code]), added=additions, native_overrides=replaced,
                                regional_choices=len(REGION_FORMS[code]), total=len(face.getBestCmap()))
            print(code, report[code], flush=True)
        faces.append(output)
    for font in donors.values():
        font.close()
    out = BUILD / FILE
    subprocess.run(["node", "--max-old-space-size=7800", str(tool), "-x", "-o", str(out), *map(str, faces)],
                   check=True)
    out.replace(DIST / FILE)
    for name in ("OFL.txt", "sources.tsv", "sc-forms.tsv", "region-forms.tsv"):
        shutil.copyfile(ROOT / name, DIST / name)
    shutil.copyfile(ROOT / "licenses" / "Unicode-LICENSE.txt", DIST / "Unicode-LICENSE.txt")
    (DIST / "coverage.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(f"{FILE}  {(DIST / FILE).stat().st_size:,} bytes. {len(coverage):,} shared public code points.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="Download missing fonts from their upstream projects")
    parser.add_argument("--tool", type=Path, default=ROOT / "node_modules/otb-ttc-bundle/bin/otb-ttc-bundle")
    args = parser.parse_args()
    build(args.fetch, args.tool)
