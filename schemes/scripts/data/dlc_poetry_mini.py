"""Make the compact poetry edition by selecting exact entries from its standard edition.

SPDX-License-Identifier: GPL-3.0-only
"""
import io
import json
import sqlite3
import zipfile

from .dlc_poetry import archive_module, file_digest, write_module


def compact_partition_sizes(codes):
    """Divide ordered codes by index cost relative to Rime's per-entry allocation."""
    previous = []
    cumulative = [0]
    for code in codes:
        syllables = code.split()
        # A long entry uses about 4 bytes per trailing syllable plus its compressed
        # text. Rime reserves 64 bytes per entry. New prefix blocks cost extra.
        cost = 8 + 6 * len(syllables) - 64
        for depth, size in ((1, 4), (2, 20), (3, 20)):
            if len(syllables) > depth and syllables[:depth] != previous[:depth]:
                cost += size
        cumulative.append(cumulative[-1] + cost)
        previous = syllables
    count = len(cumulative) - 1
    if count < 32:
        raise ValueError('Too few entries for the poetry table layout')
    if cumulative[-1] <= 0:
        return [count * (i + 1) // 32 - count * i // 32 for i in range(32)]
    cuts = [0]
    for part in range(1, 32):
        end = cuts[-1] + 1
        while end < count - (32 - part) and cumulative[end] * 32 < cumulative[-1] * part:
            end += 1
        cuts.append(end)
    cuts.append(count)
    return [end - start for start, end in zip(cuts, cuts[1:])]


def build_mini(standard, sources, directory, output, revision, weight):
    record = json.loads((sources / 'poetry/mini-selection.json').read_text('utf-8'))
    source = sources / 'poetry' / record['File']
    if file_digest(source) != record['Sha256']:
        raise ValueError('Poetry selection differs from its source record')
    wanted = set(source.read_text('utf-8').splitlines())
    if len(wanted) != record['SelectedTexts'] or '' in wanted:
        raise ValueError('Invalid poetry selection')
    found = set()
    count = 0
    db = sqlite3.connect(':memory:')
    try:
        db.execute('CREATE TABLE words(code TEXT NOT NULL,text TEXT NOT NULL,PRIMARY KEY(code,text)) WITHOUT ROWID')
        with zipfile.ZipFile(standard) as archive:
            parent = json.loads(archive.read('stellae_dlc/poetry/SOURCE.json'))
            if parent['Id'] != 'poetry' or parent['UniformWeight'] != weight:
                raise ValueError('Invalid standard edition')
            for index in range(32):
                with archive.open(f'stellae_dlc/poetry/words_{index:02d}.dict.yaml') as raw, io.TextIOWrapper(raw, encoding='utf-8') as lines:
                    for line in lines:
                        if line.rstrip() == '...':
                            break
                    for line in lines:
                        text, code, raw_weight = line.rstrip('\r\n').split('\t')
                        if text not in wanted:
                            continue
                        if int(raw_weight) != weight:
                            raise ValueError('Standard edition weight differs')
                        db.execute('INSERT INTO words VALUES (?,?)', (code,text))
                        found.add(text)
                        count += 1
        if found != wanted or not 0 < count < parent['Build']['ChineseRows']:
            raise ValueError('Selection is not a proper subset of the standard edition')
        report = {'Edition':'mini', 'ChineseRows':count, 'EnglishRows':0, 'NativeTableShards':32,
                  'SelectedTexts':len(found), 'ParentRevision':parent['Revision'],
                  'ParentRows':parent['Build']['ChineseRows'], 'Selection':record['Selection'],
                  'SelectionSha256':record['Sha256']}
        codes = (row[0] for row in db.execute('SELECT code FROM words ORDER BY code,text'))
        write_module(db, report, sources, directory, revision+'-mini', weight, compact_partition_sizes(codes))
    finally:
        db.close()
    return {'ChineseRows':count, 'EnglishRows':0, 'Build':report, **archive_module(directory, output)}
