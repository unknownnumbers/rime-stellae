# SPDX-License-Identifier: GPL-3.0-only
"""Generate the source-tree license index from explicit upstream notice records."""
import argparse
import copy
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    mapping = json.loads((ROOT / 'licenses/package-sources.json').read_text('utf-8'))
    originals = json.loads((ROOT / 'licenses/third-party-source-manifest.json').read_text('utf-8'))
    notices = {item['path']: item for item in originals['files']}
    sources = mapping['sources']
    scheme_index = ROOT / 'schemes/licenses/file-licenses.json'
    scheme_records = {}
    if scheme_index.is_file():
        nested = json.loads(scheme_index.read_text('utf-8'))
        for key, original in nested['sources'].items():
            source = copy.deepcopy(original)
            for field in ('notices', 'evidence'):
                if field in source:
                    source[field] = ['schemes/' + name for name in source[field]]
            sources['schemes:' + key] = source
        for original in nested['files']:
            record = copy.deepcopy(original)
            record['path'] = 'schemes/' + record['path']
            record['source_ids'] = ['schemes:' + key for key in record.get('source_ids', [])]
            record['references'] = ['schemes/' + name for name in record.get('references', [])]
            if 'notice_record' in record:
                record['notice_record'] = 'schemes/' + record['notice_record']
            scheme_records[record['path']] = record
        nested_originals = json.loads((ROOT / 'schemes/licenses/third-party-source-manifest.json').read_text('utf-8'))
        for original in nested_originals['files']:
            notice = {**original, 'path': 'schemes/' + original['path']}
            notices[notice['path']] = notice
    files = []
    for path in sorted(ROOT.rglob('*')):
        if not path.is_file():
            continue
        relative = path.relative_to(ROOT)
        if any(part in {'.git', '__pycache__', 'work', 'out', '.venv', '.pytest_cache'}
               for part in relative.parts):
            continue
        name = relative.as_posix()
        if name.startswith('schemes/'):
            if name not in scheme_records:
                raise SystemExit('Scheme license index is stale: ' + name)
            record = scheme_records[name]
        elif name in notices:
            record = {'path': name, 'source_ids': [], 'references': [],
                      'notice_record': name}
        else:
            if name in {"installer/script-fonts/NotoSans-OFL.txt", "installer/script-fonts/NotoSans-VariableFont_wdth,wght.ttf"}:
                ids = ['noto-sans']
            elif name in {'scripts/fonts/kai/sc-forms.tsv', 'scripts/fonts/kai/region-forms.tsv',
                          'scripts/fonts/kai/licenses/Unicode-LICENSE.txt'}:
                ids = ['kai-unihan']
            elif name in {'scripts/fonts/kai/OFL.txt', 'scripts/fonts/kai/sources.tsv'}:
                ids = ['stellae-kai']
            elif name.startswith('installer/script-fonts/'):
                ids = ['latin-modern']
            elif name == 'installer/default-fonts/NOTICE.txt':
                ids = ['project-docs', 'candidate-font']
            elif path.suffix == '.md' or name in {'LICENSE-DOCS'}:
                ids = ['project-docs']
            elif name.startswith('native/weasel/') and name.endswith('.patch'):
                ids = ['project-code', 'weasel', 'native-dependencies']
            elif name.startswith('native/engine/') and name.endswith('.patch'):
                ids = ['project-code', 'librime-lua' if 'lua' in path.name else 'librime']
            else:
                ids = ['project-code']
            references = sorted({notice for key in ids for notice in sources[key]['notices']})
            record = {'path': name, 'source_ids': ids, 'references': references}
        files.append(record)
    index = {
        'format': 'stellae-file-license-index-v1',
        'scope': 'License scope for every file in this source snapshot. Third-party notices retain their original terms. Generated installer payloads have a separate per-file license index.',
        'project_program_license': 'GPL-3.0-only',
        'project_original_documentation_license': 'CC-BY-SA-4.0',
        'sources': sources,
        'files': files,
    }
    # The index describes itself on the first generation as well.
    if not any(item['path'] == 'licenses/file-licenses.json' for item in files):
        files.append({'path': 'licenses/file-licenses.json',
                      'source_ids': ['project-code'], 'references': ['LICENSE']})
        files.sort(key=lambda item: item['path'])
    text = json.dumps(index, ensure_ascii=False, indent=2) + '\n'
    target = ROOT / 'licenses/file-licenses.json'
    for name, notice in notices.items():
        data = (ROOT / name).read_bytes()
        blob = b'blob ' + str(len(data)).encode('ascii') + b'\0' + data
        if len(data) != notice['bytes'] or hashlib.sha256(data).hexdigest() != notice['sha256']:
            raise SystemExit('Upstream notice differs: ' + name)
        if hashlib.sha1(blob).hexdigest() != notice['git_blob_sha1']:
            raise SystemExit('Upstream notice blob differs: ' + name)
    if args.check:
        if target.read_text('utf-8') != text:
            raise SystemExit('License index is stale; run licenses/build_index.py')
    else:
        target.write_text(text, encoding='utf-8', newline='\n')
    print(json.dumps({'source_files': len(files), 'original_notices': len(notices)}))


if __name__ == '__main__':
    main()
