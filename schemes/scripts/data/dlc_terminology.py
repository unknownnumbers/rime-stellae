"""Add introductory terminology and public frequency bands to the science catalogs."""
# SPDX-License-Identifier: GPL-3.0-only
from collections import defaultdict
import csv
import json
import re

BASE_WEIGHT = 100
HAN = re.compile(r'[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\U00020000-\U000323af]{2,}')
OPTIONAL = re.compile(r'\[([\u3400-\u4dbf\u4e00-\u9fff]+)\]')
BRACKETS = {'(': ')', '（': '）', '[': ']', '［': '］', '{': '}', '【': '】'}
COLUMNS = {'中文名稱': 'TC', '中國大陸譯名': 'SC'}
SOURCE_CORRECTIONS = {
    ('15318', '237', 'SC', '场效应应晶体管'): '场效应晶体管',
    ('15318', '660', 'TC', '全内反射'): '全內反射',
}


def band_multiplier(domain):
    return 2 if domain == 'math' else 1


def weight_rule(domain):
    factor = band_multiplier(domain)
    return ("New terms start at 100. A term already present in the domain catalog and "
            f"attested by an additional glossary receives {400 * factor} at Zipf >= 1 or "
            f"{800 * factor} at Zipf >= 2. Scores use exact Chinese word entries in wordfreq 3.1.1.")


def rows(path, delimiter=','):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        yield from csv.DictReader(stream, delimiter=delimiter)


def top_level_names(value):
    endings, start = [], 0
    for index, char in enumerate(value):
        if char in BRACKETS:
            endings.append(BRACKETS[char])
        elif endings and char == endings[-1]:
            endings.pop()
        elif char in ',，;；、' and not endings:
            yield value[start:index]
            start = index + 1
    yield value[start:]


def dataset_names(folder, dataset):
    computing = dataset in ('15406', '15407')
    for row in rows(folder / (dataset + '.csv')):
        for column, form in COLUMNS.items():
            value = row.get(column, '')
            if computing:
                names = re.split(r'[;；]', value)
            else:
                names = []
                for part in top_level_names(value):
                    expanded = OPTIONAL.sub(r'\1', part.strip().replace('［', '[').replace('］', ']'))
                    names.extend(expanded.split('或') if ' or ' in row['英文名稱'].lower() else [expanded])
            for name in names:
                name = name.strip()
                if HAN.fullmatch(name) and (computing or len(name) <= 24):
                    yield SOURCE_CORRECTIONS.get((dataset, row['序號'], form, name), name), form, (dataset, row['序號'])


def glossary(folder, domain, to_tc):
    """Map each source form to its originating dataset rows."""
    found = defaultdict(set)
    datasets = {'math': ('15444',), 'physics': ('15318',), 'computer': ('15406', '15407')}
    for dataset in datasets[domain]:
        for name, form, reference in dataset_names(folder, dataset):
            found[name, form].add(reference)
    if domain == 'math':
        corroborated = defaultdict(set)
        for dataset in ('15443', '15290'):
            for name, form, reference in dataset_names(folder, dataset):
                corroborated[to_tc.convert(name) if form == 'SC' else name].add(reference)
        text = (folder / 'wikibooks-173758.wiki').read_text('utf-8')
        terms = set(re.findall(r"'''([^'\r\n]+)'''", text))
        for heading in re.findall(r'(?m)^=+([^=\r\n]+)=+\s*$', text):
            terms.update(re.split('[、及与和]', heading))
        for term in terms:
            term = term.strip()
            refs = corroborated.get(to_tc.convert(term))
            if HAN.fullmatch(term) and refs:
                found[term, 'SC'].update(refs | {('wikibooks', '173758')})
        for row in rows(folder / 'cited-concepts.tsv', '\t'):
            found[row['term'], 'SC'].add(('sciencepress', row['pages']))
    for name, form in list(found):
        if form == 'SC' and (name, 'TC') in found:
            found[name, 'TC'].update(found.pop((name, 'SC')))
    return found


def weighted_catalog(sources, domain, base, cedict, reader):
    folder = sources / 'terminology'
    terms = glossary(folder, domain, reader.to_tc)
    factor = band_multiplier(domain)
    bands = {row['word']: int(row['weight']) * factor for row in rows(folder / 'frequency-bands.tsv', '\t')}
    reviews = {row['term']: row['code'] for row in rows(folder / 'readings.tsv', '\t') if row['domain'] == domain}
    known = defaultdict(set)
    for entry in cedict:
        if entry['code'] and len(entry['text']) == len(entry['code'].split()):
            known[entry['text']].add(entry['code'])
    paired = defaultdict(set)
    for (term, form), refs in terms.items():
        if form == 'TC':
            for ref in refs:
                paired[ref].add(reader.to_sc.convert(term))
    weights = {key: BASE_WEIGHT for key in base}
    original_names = {name for name, _ in base}
    for (term, form), refs in terms.items():
        if form == 'SC' and any(term in paired[ref] for ref in refs):
            continue
        value, _ = reader.read(term, source_sc=(form == 'SC'), poetry=False)
        if value is None:
            continue
        name, code = value
        if name in reviews:
            code = reviews[name]
        elif len(known[name]) == 1:
            code = next(iter(known[name]))
        elif known[name] and code not in known[name]:
            continue
        key = name, code
        if key in base:
            weights[key] = bands.get(reader.to_sc.convert(name), BASE_WEIGHT)
        elif name not in original_names:
            weights[key] = BASE_WEIGHT
    if any((name, code) not in weights or len(name) != len(code.split()) or
           not reader.syllables.issuperset(code.split()) for name, code in reviews.items()):
        raise ValueError('An annotated term or pronunciation is missing from ' + domain)
    return weights, {'SourceForms': len(terms), 'Added': len(weights) - len(base),
                     'Reweighted': sum(w > BASE_WEIGHT for w in weights.values()), 'ReviewedReadings': len(reviews)}


def credits(sources, domain):
    folder = sources / 'terminology'
    metadata = json.loads((folder / 'sources.json').read_bytes())
    notices = ['OGDL-Taiwan-1.0.txt', 'NOTICE-wordfreq.txt', 'LICENSE-wordfreq.txt',
               'NAER-COMPUTER-NOTICE.txt' if domain == 'computer' else 'NAER-ATTRIBUTION.txt']
    if domain == 'math':
        notices.append('MATH-SOURCES.txt')
    records = [record for record in metadata['sources'] if record['domain'] == domain]
    return records + [metadata['frequency']], {name: (folder / name).read_bytes() for name in notices}
