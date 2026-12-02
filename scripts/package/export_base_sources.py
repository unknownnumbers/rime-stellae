"""Assemble the corresponding source archive for the bundled frontend."""
# SPDX-License-Identifier: GPL-3.0-only
from io import BytesIO
import json
from pathlib import Path
from zipfile import ZipFile
import argparse


def public_frontend(original):
    output = BytesIO()
    with ZipFile(BytesIO(original)) as source, ZipFile(output, 'w') as public:
        public.comment = source.comment
        settings = {name for name in source.namelist()
                    if name.lower().endswith(('.suo', '.vcxproj.user'))}
        index_name = 'source-archive-manifest.json'
        index = json.loads(source.read(index_name))
        indexed = {row['path'] for row in index['files']}
        if not settings.issubset(indexed):
            raise ValueError('The upstream source inventory does not match the archive.')
        index['files'] = [row for row in index['files'] if row['path'] not in settings]
        for entry in source.infolist():
            if entry.filename in settings:
                continue
            data = ((json.dumps(index, ensure_ascii=False, indent=2) + '\n').encode()
                    if entry.filename == index_name else source.read(entry))
            public.writestr(entry, data)
    return output.getvalue()


def export_base(source_path, output_path):
    with ZipFile(source_path) as source, ZipFile(output_path, 'w') as public:
        public.comment = source.comment
        if source.namelist().count('frontend-source.zip') != 1:
            raise ValueError('Expected a single assembled frontend source archive.')
        for entry in source.infolist():
            data = source.read(entry)
            if entry.filename == 'frontend-source.zip':
                data = public_frontend(data)
            public.writestr(entry, data)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    export_base(args.source, args.output)
