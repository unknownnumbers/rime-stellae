"""Extract frequency bands for published glossary headwords from the pinned wordfreq wheel."""
# SPDX-License-Identifier: GPL-3.0-only
import argparse
import gzip
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile

from .dlc_readings import MaxMatchConverter
from .dlc_terminology import glossary


def extract(member, sources):
    import msgpack

    dictionaries = sources / 'readings/opencc'
    to_tc = MaxMatchConverter([dictionaries / 'STCharacters.txt', dictionaries / 'STPhrases.txt'])
    to_sc = MaxMatchConverter([dictionaries / 'TSCharacters.txt', dictionaries / 'TSPhrases.txt'])
    wanted = set()
    for domain in ('math', 'physics', 'computer'):
        for name, form in glossary(sources / 'terminology', domain, to_tc):
            wanted.add(to_sc.convert(to_tc.convert(name) if form == 'SC' else name))
    header, *bins = msgpack.unpackb(gzip.decompress(member), raw=False)
    if header != {'format': 'cB', 'version': 1}:
        raise ValueError('Unsupported wordfreq data format')
    # Each bin is 0.01 below the preceding Zipf score, starting at 9.00.
    bands = {word: 800 if i <= 700 else 400 for i, words in enumerate(bins[:801])
             for word in words if word in wanted}
    return 'word\tweight\n' + ''.join(f'{word}\t{bands[word]}\n' for word in sorted(bands))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('wheel', type=Path)
    args = parser.parse_args()
    sources = Path(__file__).resolve().parents[2] / 'dlc/sources'
    folder = sources / 'terminology'
    record = json.loads((folder / 'sources.json').read_bytes())['frequency']
    with args.wheel.open('rb') as stream:
        if hashlib.file_digest(stream, 'sha256').hexdigest() != record['wheel_sha256']:
            raise ValueError('Unexpected wordfreq wheel')
        stream.seek(0)
        with ZipFile(stream) as wheel:
            member = wheel.read(record['member'])
    if hashlib.sha256(member).hexdigest() != record['member_sha256']:
        raise ValueError('Unexpected Chinese wordfreq data')
    (folder / 'frequency-bands.tsv').write_text(extract(member, sources), encoding='utf-8', newline='\n')


if __name__ == '__main__':
    main()
