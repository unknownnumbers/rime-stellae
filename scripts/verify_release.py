"""Verify the frontend source snapshot, licensing and portable resource inventory.

SPDX-License-Identifier: GPL-3.0-only
"""
from __future__ import annotations

import argparse
import ast
from datetime import date
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
IGNORED = {'.git', '__pycache__', 'out', 'work', '.venv', '.pytest_cache'}
MANIFEST = ROOT / 'release-manifest.json'

PRIVATE_MARKER = re.compile(
    r'(?i)(?:[a-z]:[\\/](?:Users|Portable)[\\/]|'
    r'gh[pousr]_[a-z0-9]{20,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)'
)
UNIX_PRIVATE_PATH = re.compile(r'(?i)(?<![\w./\\])/(?:Users|home)/[^/\s]+/')
FILE_PRIVATE_PATH = re.compile(r'(?i)\bfile:(?://[^/\s]*)?/(?:Users|home)/[^/\s]+/')
NON_FILE_URL = re.compile(r'''(?i)\b(?!file:)[a-z][a-z0-9+.-]*://[^\s<>"'`]+''')


def contains_private_marker(source):
    """Keep credentials and Windows paths visible while distinguishing Unix paths from URLs."""
    if PRIVATE_MARKER.search(source) or FILE_PRIVATE_PATH.search(source):
        return True
    return UNIX_PRIVATE_PATH.search(NON_FILE_URL.sub(' ', source)) is not None


def files():
    return sorted((p for p in ROOT.rglob('*') if p.is_file()
                   and not any(part in IGNORED for part in p.relative_to(ROOT).parts)),
                  key=lambda p: p.relative_to(ROOT).as_posix())


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify_licenses(payload):
    """Check license coverage, source links and retained original notice bytes."""
    index = json.loads((ROOT / 'licenses/file-licenses.json').read_text(encoding='utf-8'))
    records = index['files']
    actual = {p.relative_to(ROOT).as_posix() for p in payload}
    declared = [record['path'] for record in records]
    if len(declared) != len(set(declared)) or set(declared) != actual:
        missing = sorted(actual - set(declared))
        stale = sorted(set(declared) - actual)
        raise SystemExit(f'License index coverage differs: missing={missing}, stale={stale}')

    def require_file(name):
        path = ROOT / name
        if not path.resolve().is_relative_to(ROOT.resolve()) or not path.is_file():
            raise SystemExit(f'Missing or invalid license reference: {name}')
        return path

    sources = index['sources']
    for source in sources.values():
        for name in source.get('notices', []) + source.get('evidence', []):
            require_file(name)
    manifest = json.loads((ROOT / 'licenses/third-party-source-manifest.json').read_text(encoding='utf-8'))
    originals = {record['path']: record for record in manifest['files']}
    nested_notices = ROOT / 'schemes/licenses/third-party-source-manifest.json'
    if nested_notices.is_file():
        for record in json.loads(nested_notices.read_text(encoding='utf-8'))['files']:
            name = 'schemes/' + record['path']
            originals[name] = {**record, 'path': name}
    for name, record in originals.items():
        path = require_file(name)
        raw = path.read_bytes()
        if len(raw) != record['bytes'] or digest(path) != record['sha256']:
            raise SystemExit(f'Retained upstream notice differs: {name}')
        blob = b'blob ' + str(len(raw)).encode('ascii') + b'\0' + raw
        if hashlib.sha1(blob).hexdigest() != record['git_blob_sha1']:
            raise SystemExit(f'Retained upstream notice Git blob differs: {name}')
    for record in records:
        for name in record.get('references', []):
            require_file(name)
        for name in record.get('source_ids', []):
            if name not in sources:
                raise SystemExit(f'Unknown license source in {record["path"]}: {name}')
        if 'notice_record' in record:
            original = originals.get(record['notice_record'])
            if not original or digest(ROOT / record['path']) != original['sha256']:
                raise SystemExit(f'Upstream notice copy differs: {record["path"]}')
    return len(records), len(originals)


def sync_native_inventory(root, write=False):
    """Derive local test, patch and installer identities from the reviewed source tree."""
    native = root / 'native/source-manifest.json'
    installer = root / 'installer/bundle-inputs.json'
    manifest = json.loads(native.read_bytes())
    spec = json.loads(installer.read_bytes())
    index = json.loads((root / 'native/frontend-source-files.json').read_bytes())
    sources = {row['path']: row['sha256'] for row in index['files'] if not row.get('deleted')}
    changes = []

    def update(row, key, value, name):
        if row[key] != value:
            changes.append(name)
            row[key] = value

    for row in manifest['patches'] + manifest['tests']:
        if 'sha256' not in row:
            continue
        name = row['path']
        digest = hashlib.sha256((root / name).read_bytes()).hexdigest()
        if row.get('id') == 'stellae61052' and digest != index['patchSha256']:
            raise SystemExit('Refresh native/frontend-source-files.json from the patched frontend sources first.')
        update(row, 'sha256', digest, name)

    selected = spec['nativeFrontend']['sourceFiles']
    for path in selected:
        if path not in sources:
            raise SystemExit('Missing pinned frontend file in native/frontend-source-files.json: ' + path)
        update(selected, path, sources[path], path)
    if changes and not write:
        raise SystemExit('Run scripts/verify_release.py --write-manifest to sync: ' + ', '.join(changes))
    if changes:
        for path, obj in ((native, manifest), (installer, spec)):
            if json.loads(path.read_bytes()) != obj:
                path.write_text(json.dumps(obj, indent=2, ensure_ascii=False) + '\n', encoding='utf-8', newline='\n')
        print('Updated native inputs: ' + ', '.join(changes))
    return changes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write-manifest', action='store_true', help='Record a new reviewed source snapshot before committing')
    parser.add_argument('--require-yaml', action='store_true', help='Require PyYAML for YAML syntax checks')
    parser.add_argument('--date', type=date.fromisoformat, default=date.today(),
                        help='Source snapshot date in YYYY-MM-DD form when writing the manifest')
    args = parser.parse_args()
    scheme_verifier = ROOT / 'schemes/scripts/verify_release.py'
    if scheme_verifier.is_file():
        command = [sys.executable, str(scheme_verifier)]
        if args.require_yaml:
            command.append('--require-yaml')
        subprocess.run(command, cwd=ROOT / 'schemes', check=True)
    sync_native_inventory(ROOT, args.write_manifest)
    if args.write_manifest:
        subprocess.run([sys.executable, str(ROOT / 'licenses/build_index.py')], cwd=ROOT, check=True)
    payload = files()
    forbidden_extensions = {'.dll', '.exe', '.pdb', '.dmp', '.log', '.userdb'}
    for path in payload:
        if path.is_symlink() or path.suffix.lower() in forbidden_extensions or '.userdb' in path.name:
            raise SystemExit(f'Unexpected runtime or personal file: {path.relative_to(ROOT)}')
        if path.stat().st_size >= 100_000_000:
            raise SystemExit(f'File exceeds this source snapshot size limit: {path.relative_to(ROOT)}')
    python_count = json_count = yaml_count = 0
    try:
        import yaml
    except ImportError:
        yaml = None
        if args.require_yaml:
            raise SystemExit('Install PyYAML to perform required YAML syntax checks')
    for path in payload:
        # The scheme verifier checks its declared binary resources, original
        # notices, syntax and private markers using its own source inventory.
        if path.relative_to(ROOT).parts[0] == 'schemes':
            continue
        if path.suffix.lower() in {'.ico', '.png'} or path.relative_to(ROOT).as_posix() in {
                'installer/script-fonts/NotoSans-VariableFont_wdth,wght.ttf',
                'installer/script-fonts/lmroman10-regular.otf', 'installer/script-fonts/latinmodern-math.otf'}:
            continue
        try:
            source = path.read_text(encoding='utf-8-sig')
        except UnicodeDecodeError:
            # Original third-party HTML notices can use a declared legacy encoding.
            if path.suffix.lower() not in {'.html', '.htm'}:
                raise SystemExit(f'Unexpected non-text source: {path.relative_to(ROOT)}')
            continue
        if contains_private_marker(source):
            raise SystemExit(f'Personal path or credential marker in {path.relative_to(ROOT)}')
        if path.suffix == '.py':
            ast.parse(source, filename=str(path.relative_to(ROOT)))
            python_count += 1
        elif path.suffix == '.json':
            json.loads(source)
            json_count += 1
        elif path.suffix in {'.yaml', '.yml'} and yaml is not None:
            header = source.split('\n...\n', 1)[0] if '.dict.' in path.name else source
            yaml.safe_load(header)
            yaml_count += 1
        # Preserve upstream notices verbatim, including links relative to their
        # original repositories. Validate links in authored project documents.
        relative = path.relative_to(ROOT)
        if path.suffix == '.md' and relative.parts[0] != 'licenses':
            for target in re.findall(r'(?<!!)\[[^\]]*\]\(([^)]+)\)', source):
                if re.match(r'^[a-zA-Z][a-zA-Z0-9+.-]*:', target) or target.startswith('#'):
                    continue
                target = target.split('#', 1)[0]
                if target and not (path.parent / target).exists():
                    raise SystemExit(f'Missing link in {path.relative_to(ROOT)}: {target}')
    licensed_count, notice_count = verify_licenses(payload)
    records = [{
        'path': path.relative_to(ROOT).as_posix(),
        'bytes': path.stat().st_size,
        'sha256': digest(path),
    } for path in payload if path != MANIFEST]
    if args.write_manifest:
        manifest = {
            'format': 'stellae-source-release-v1',
            'date': args.date.isoformat(),
            'kind': 'frontend-and-input-scheme-source',
            'frontendVersion': '0.17.4.61052',
            'bundleVersion': json.loads((ROOT / 'installer/bundle-inputs.json').read_text('utf-8'))['bundleVersion'],
            'nativeBinariesIncluded': False,
            'personalLearningIncluded': False,
            'productionInputSchemesIncluded': scheme_verifier.is_file(),
            'syntheticTestFixturesIncluded': True,
            'sourceDescription': 'See docs/SOURCES.md for pinned upstreams, modifications and shared resources.',
            'files': records,
        }
        MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8', newline='\n')
    else:
        manifest = json.loads(MANIFEST.read_text(encoding='utf-8'))
        expected = {record['path']: record for record in manifest['files']}
        actual = {record['path']: record for record in records}
        if expected != actual:
            changed = sorted(name for name in expected.keys() | actual.keys()
                             if expected.get(name) != actual.get(name))
            raise SystemExit('Source snapshot differs from release-manifest.json: '
                             + ', '.join(changed[:10]))
    print(json.dumps({
        'verifiedFiles': len(records), 'pythonParsed': python_count,
        'jsonParsed': json_count, 'yamlParsed': yaml_count,
        'yamlParserAvailable': yaml is not None,
        'personalMarkers': 0, 'missingMarkdownLinks': 0,
        'licensedFiles': licensed_count, 'retainedNotices': notice_count,
    }, ensure_ascii=False))


if __name__ == '__main__':
    main()
