"""Extend the verse catalog from the pinned historical collections.

SPDX-License-Identifier: GPL-3.0-only
"""
from collections import Counter
from concurrent.futures import ProcessPoolExecutor, as_completed
import csv
import hashlib
import io
import json
from pathlib import Path
import tempfile
import zipfile

from .dlc_readings import Readings
from .poetry_cleaner import clean_poem


def historical_manifest(sources):
    return json.loads((sources / 'poetry/historical-manifest.json').read_text('utf-8'))


_reader = None


def _init_readings(wheel, dictionaries, syllables):
    global _reader
    _reader = Readings(wheel, dictionaries, syllables)


def _annotate(job):
    archive_path, record, output = job
    with zipfile.ZipFile(archive_path) as archive:
        data = archive.read(record['path'])
    if len(data) != record['bytes'] or hashlib.sha256(data).hexdigest() != record['sha256']:
        raise ValueError('Historical source member checksum differs')
    readings, cleaning, reviews, unknown = Counter(), Counter(), Counter(), Counter()
    works = 0
    with io.TextIOWrapper(io.BytesIO(data), encoding='utf-8-sig', newline='') as stream, \
            output.open('w', encoding='utf-8', newline='\n') as rows:
        source = csv.DictReader(stream)
        if source.fieldnames != ['题目', '朝代', '作者', '内容']:
            raise ValueError('Unexpected historical source columns')
        for work in source:
            if work['朝代'] != record['period']:
                raise ValueError('Historical period differs from member record')
            works += 1
            # This collection uses ASCII ? for missing glyphs. An unresolved
            # character invalidates its clause, including both adjacent fragments.
            body = work['内容'].replace('?', '\ufffd')
            clauses, counts, flags = clean_poem(body.splitlines())
            cleaning.update(counts)
            reviews.update(flag['reason'] for flag in flags)
            for clause in clauses:
                value, detail = _reader.read(clause['text'], source_sc=True)
                readings['InputClauses'] += 1
                if value is None:
                    readings[detail['Reason']] += 1
                    if 'Character' in detail:
                        unknown[f"U+{ord(detail['Character']):04X}"] += 1
                    continue
                text, code = value
                rows.write(f'{code}\t{text}\n')
                readings['EncodedClauses'] += 1
                readings['NormalizedText'] += detail['NormalizedText']
                readings['ContextualFinalReturn'] += detail['FinalReturnRule']
                readings['OriginalCharacterFallbacks'] += detail['OriginalCharacterFallbacks']
                readings['UnicodeCharacterFallbacks'] += detail['UnicodeCharacterFallbacks']
    if works != record['works']:
        raise ValueError('Historical source work count differs')
    return record['period'], works, output, readings, cleaning, reviews, unknown


def extend_catalog(connection, report, sources, work, syllables, *, workers=2, progress=False):
    """Merge (code, text) identities, retaining every existing pronunciation."""
    manifest = historical_manifest(sources)
    archive = sources / 'poetry' / manifest['archive']
    with archive.open('rb') as stream:
        if hashlib.file_digest(stream, 'sha256').hexdigest() != manifest['archive_sha256']:
            raise ValueError('Historical corpus checksum differs')
    original_count = report['ChineseRows']
    periods = {}
    readings, cleaning, reviews, unknown = Counter(), Counter(), Counter(), Counter()
    connection.execute('CREATE TEMP TABLE historical_rows(code TEXT NOT NULL, text TEXT NOT NULL)')
    connection.execute('PRAGMA cache_size=-65536')
    with tempfile.TemporaryDirectory(dir=work) as staging:
        jobs = [(archive, record, Path(staging) / f'{index}.tsv')
                for index, record in enumerate(manifest['files'])]
        wheel = sources / 'readings/pypinyin-0.55.0-py2.py3-none-any.whl'
        vendor = (Path(staging) / 'vendor').resolve()
        with zipfile.ZipFile(wheel) as dependencies:
            if not all((vendor / name).resolve().is_relative_to(vendor) for name in dependencies.namelist()):
                raise ValueError('Invalid pinned dependency member')
            dependencies.extractall(vendor)
        with ProcessPoolExecutor(max_workers=workers, initializer=_init_readings,
                                 initargs=(vendor, sources / 'readings/opencc', syllables)) as pool:
            pending = [pool.submit(_annotate, job) for job in jobs]
            for task in as_completed(pending):
                period, works, output, observed, decisions, issues, missing = task.result()
                readings.update(observed)
                cleaning.update(decisions)
                reviews.update(issues)
                unknown.update(missing)
                counts = periods.setdefault(period, Counter())
                counts.update(Works=works, Clauses=observed['InputClauses'])
                with output.open(encoding='utf-8') as stream:
                    connection.executemany('INSERT INTO historical_rows VALUES (?,?)',
                                           (row.rstrip('\n').split('\t') for row in stream))
                connection.commit()
                output.unlink()
                if progress:
                    print(f"Historical records processed: {sum(v['Works'] for v in periods.values())}", flush=True)
    if not readings['InputClauses'] or readings['EncodedClauses'] < 0.995 * readings['InputClauses']:
        raise ValueError('Historical reading coverage check failed')
    if progress:
        print('Merging historical verse with the original catalog.', flush=True)
    connection.execute('INSERT OR IGNORE INTO words SELECT DISTINCT code,text FROM historical_rows ORDER BY code,text')
    connection.execute('DROP TABLE historical_rows')
    connection.commit()
    report['ChineseRows'] = connection.execute('SELECT COUNT(*) FROM words').fetchone()[0]
    report['HistoricalVerse'] = {
        'OriginalCatalogRows': original_count, 'AddedCatalogRows': report['ChineseRows'] - original_count,
        'WorkRecords': sum(v['Works'] for v in periods.values()),
        'Periods': {key: dict(value) for key, value in sorted(periods.items())},
        'Readings': dict(readings), 'CleaningDecisions': dict(cleaning),
        'ReviewFlags': dict(reviews), 'UnsupportedCharacters': dict(unknown),
    }
