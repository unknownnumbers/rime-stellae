"""Exercise weight tiers, source variants and existing readings with synthetic terms."""
# SPDX-License-Identifier: GPL-3.0-only
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'scripts'))
from data import dlc_terminology


class Identity:
    def convert(self, word):
        return word.replace('鄰', '邻')


class Reader:
    to_tc = to_sc = Identity()
    syllables = {'a', 'ba', 'ca'}

    def read(self, word, *, source_sc, poetry):
        return (word, 'a ba'), {}


class TeachingVocabulary(unittest.TestCase):
    def test_reweight_only_preexisting_terms_with_support(self):
        forms = {('鄰域', 'TC'): {(1, 1)}, ('邻域', 'SC'): {(1, 1)},
                 ('新詞', 'TC'): {(1, 2)}, ('保留', 'TC'): {(1, 3)}}
        base = {('鄰域', 'a ba'), ('保留', 'a ca'), ('別詞', 'a ba')}
        with tempfile.TemporaryDirectory() as temp, patch.object(dlc_terminology, 'glossary', return_value=forms):
            folder = Path(temp) / 'terminology'
            folder.mkdir()
            (folder / 'readings.tsv').write_text('domain\tterm\tcode\n', encoding='utf-8')
            (folder / 'frequency-bands.tsv').write_text('word\tweight\n邻域\t800\n新詞\t400\n別詞\t800\n',
                                                        encoding='utf-8')
            for domain, expected in [('math', 1600), ('physics', 800), ('computer', 800)]:
                with self.subTest(domain=domain):
                    weights, report = dlc_terminology.weighted_catalog(Path(temp), domain, base, [], Reader())
                    self.assertEqual(weights, {('鄰域', 'a ba'): expected, ('新詞', 'a ba'): 100,
                                               ('保留', 'a ca'): 100, ('別詞', 'a ba'): 100})
                    self.assertEqual((report['Added'], report['Reweighted']), (1, 1))
