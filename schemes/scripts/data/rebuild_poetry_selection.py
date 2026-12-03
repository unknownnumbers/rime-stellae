"""Rebuild the poetry_mini selection from the locked verse sources and an attributed quote snapshot.

Run as python -m data.rebuild_poetry_selection from the scripts directory.
SPDX-License-Identifier: GPL-3.0-only
"""
import argparse
import bz2
from collections import Counter, defaultdict
import csv
import io
from pathlib import Path
import re
import xml.etree.ElementTree as ET
import zipfile

from .dlc_poetry import file_digest, iter_sources, write_json
from .dlc_historical_verse import historical_manifest
from .dlc_readings import MaxMatchConverter
from .poetry_cleaner import clean_poem

SNAPSHOT = 'zhwikiquote-20261201-pages-articles.xml.bz2'
SNAPSHOT_URL = 'https://dumps.wikimedia.org/zhwikiquote/20261201/' + SNAPSHOT
SNAPSHOT_SHA256 = 'e15ec551794af2ecb9d5b2e4d9e3dab2e60b0940ea1699b41f84ddae3a86a5d5'
HAN = re.compile(r'[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\U00020000-\U000323af\u3007]+')
PAUSE = re.compile(r'\s*[,，。；;！!？?：:]\s*')
REF = re.compile(r'<ref\b[^>]*?(?:/\s*>|>.*?</ref\s*>)', re.I | re.S)
LINK = re.compile(r'\[\[([^\[\]]+)\]\]')
TEMPLATE = re.compile(r'\{\{[^{}]*\}\}')


def quote_clauses(line, converter):
    line = LINK.sub(lambda item: item[1].split('|')[-1], line)
    line = TEMPLATE.sub(' ', line).replace("''", '')
    previous = ''
    end = 0
    for match in HAN.finditer(line):
        unit = converter.convert(match[0]) if 4 <= len(match[0]) <= 48 else ''
        pair = (previous, unit) if previous and unit and PAUSE.fullmatch(line[end:match.start()]) else None
        yield unit, pair
        previous, end = unit, match.end()


def quotation_evidence(dump, converter):
    if file_digest(dump) != SNAPSHOT_SHA256:
        raise ValueError('The quote snapshot differs from its declared revision')
    pages = 0
    frequency, pairs = Counter(), set()
    with bz2.open(dump) as stream:
        for _, page in ET.iterparse(stream, events=('end',)):
            if page.tag.rsplit('}', 1)[-1] != 'page':
                continue
            if page.findtext('{*}ns') == '0' and page.find('{*}redirect') is None:
                pages += 1
                body = REF.sub(' ', page.findtext('{*}revision/{*}text', ''))
                hits = set()
                for line in body.splitlines():
                    if not line.lstrip().startswith(('*', '#', ':*')):
                        continue
                    for unit, pair in quote_clauses(line, converter):
                        if len(unit) >= 5:
                            hits.add(unit)
                        if pair:
                            pairs.add(pair)
                frequency.update(hits)
            page.clear()
    return {unit for unit, n in frequency.items() if n >= 2}, pairs, pages


def works(sources):
    for group, path, paragraphs in iter_sources(sources):
        yield group, paragraphs, path.startswith('宋词/')
    history = historical_manifest(sources)
    with zipfile.ZipFile(sources / 'poetry' / history['archive']) as volume:
        for record in history['files']:
            with volume.open(record['path']) as raw, io.TextIOWrapper(raw, encoding='utf-8-sig', newline='') as text:
                for work in csv.DictReader(text):
                    yield work['朝代'], work['内容'].replace('?', '\ufffd').splitlines(), True


def one_character_apart(line, alternatives):
    if len(line) < 5:
        return False
    return any(len(line) == len(other) and sum(a != b for a,b in zip(line,other)) == 1
               for other in alternatives)


def quoted_neighbors(left, right, following, preceding):
    if left in following:
        options = following[left]
        if right in options or one_character_apart(right, options):
            return True
    return right in preceding and one_character_apart(left, preceding[right])


def gather(sources, dump):
    dictionaries = sources / 'readings/opencc'
    sc = MaxMatchConverter([dictionaries/'TSCharacters.txt', dictionaries/'TSPhrases.txt'])
    tc = MaxMatchConverter([dictionaries/'STCharacters.txt', dictionaries/'STPhrases.txt'])
    recurring, pairs, pages = quotation_evidence(dump, sc)
    following, preceding = defaultdict(set), defaultdict(set)
    for left, right in pairs:
        following[left].add(right)
        preceding[right].add(left)
    selected, groups = set(), defaultdict(Counter)
    for group, paragraphs, source_sc in works(sources):
        rows, _, _ = clean_poem(paragraphs)
        clauses = [row['text'] for row in rows if not row['variant']]
        units = [sc.convert(text) for text in clauses] if group != 'companion' else []
        in_anthology = group == 'companion'
        quoted_work = any(quoted_neighbors(a,b,following,preceding) for a,b in zip(units, units[1:]))
        if in_anthology or quoted_work:
            groups[group]['AnthologyWorks' if in_anthology else 'QuotedWorks'] += 1
            keep = (row['text'] for row in rows)
        else:
            keep = [text for text, unit in zip(clauses, units) if unit in recurring]
            if keep:
                groups[group]['RecurringLineMatches'] += len(keep)
        selected.update(tc.convert(text) if source_sc else text for text in keep)
    return selected, groups, pages


def dictionary_texts(standard, selected):
    found = set()
    with zipfile.ZipFile(standard) as archive:
        for i in range(32):
            with archive.open(f'stellae_dlc/poetry/words_{i:02d}.dict.yaml') as raw, io.TextIOWrapper(raw, encoding='utf-8') as lines:
                for line in lines:
                    if line.rstrip() == '...':
                        break
                for line in lines:
                    text = line.partition('\t')[0]
                    if text in selected:
                        found.add(text)
    return found


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dump', type=Path, required=True)
    parser.add_argument('--standard', type=Path, required=True)
    parser.add_argument('--sources', type=Path, default=Path(__file__).resolve().parents[2]/'dlc/sources')
    args = parser.parse_args()
    selected, groups, pages = gather(args.sources, args.dump)
    present = dictionary_texts(args.standard, selected)
    if not present:
        raise ValueError('No standard entries matched')
    folder = args.sources / 'poetry'
    selection = folder / 'mini-selection.txt'
    selection.write_text(''.join(line+'\n' for line in sorted(present)), encoding='utf-8', newline='\n')
    metadata = {
        'File': selection.name, 'Sha256': file_digest(selection), 'SelectedTexts': len(present),
        'UnencodableSourceTexts': len(selected-present), 'SourceGroups': {k:dict(v) for k,v in groups.items()},
        'QuotationSource': {'Project':'Chinese Wikiquote', 'Attribution':'Wikimedia contributors',
                            'Url':SNAPSHOT_URL, 'Sha256':SNAPSHOT_SHA256, 'ArticlesExamined':pages,
                            'License':'CC-BY-SA-4.0', 'LicenseUrl':'https://creativecommons.org/licenses/by-sa/4.0/',
                            'Contributors':'https://zh.wikiquote.org/wiki/Special:ListUsers'},
        'Selection': 'Complete companion anthology works, complete works matched by adjacent quoted clauses, and individual clauses quoted on at least two distinct pages. A quoted pair may have one differing character in one clause of at least five characters if its neighbor matches exactly.',
    }
    write_json(folder/'mini-selection.json', metadata)
    print(f'{len(present)} distinct encoded texts selected from {pages} quote articles.', flush=True)


if __name__ == '__main__':
    main()
