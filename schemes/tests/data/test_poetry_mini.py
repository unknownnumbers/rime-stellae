"""Regression checks for quotation matching and counting distinct source pages."""
# SPDX-License-Identifier: GPL-3.0-only

import bz2
import hashlib
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'scripts'))
from data import rebuild_poetry_selection as selection
from data.dlc_poetry_mini import compact_partition_sizes


class OriginalText:
    @staticmethod
    def convert(text):
        return text


class PoetryMiniTests(unittest.TestCase):
    def test_compact_partitions_cover_every_entry(self):
        short = ['a'] * 103
        mixed = sorted(short + [f'b c {i:03d} d e f g h i' for i in range(137)])
        for codes in (short, mixed):
            sizes = compact_partition_sizes(iter(codes))
            self.assertEqual(len(sizes), 32)
            self.assertGreater(min(sizes), 0)
            self.assertEqual(sum(sizes), len(codes))
        self.assertLessEqual(max(compact_partition_sizes(short)), 4)
        with self.assertRaises(ValueError):
            compact_partition_sizes(['a'] * 31)

    def test_four_character_verse_and_punctuation(self):
        row = '* [[關雎|關關雎鳩]], 在河之洲.'
        self.assertIn(('在河之洲', ('關關雎鳩', '在河之洲')), list(selection.quote_clauses(row, OriginalText())))
        self.assertFalse(any(pair for _, pair in selection.quote_clauses('* 《關關雎鳩》《在河之洲》', OriginalText())))

    def test_short_quote_needs_a_longer_exact_neighbor(self):
        row = '* 一重山，兩重山。山遠天高煙水寒。'
        pairs = {pair for _, pair in selection.quote_clauses(row, OriginalText()) if pair}
        self.assertEqual(pairs, {('兩重山', '山遠天高煙水寒')})
        self.assertFalse(selection.quoted_neighbors('兩重山', '山遠天高煙雨寒',
                                                   {'兩重山': {'山遠天高煙水寒'}}, {}))

    def test_one_variant_requires_an_exact_neighbor(self):
        following = {'千錘萬鑿出深山': {'烈火焚燒若等閒'}}
        preceding = {'烈火焚燒若等閒': {'千錘萬鑿出深山'}}
        self.assertTrue(selection.quoted_neighbors('千錘萬擊出深山', '烈火焚燒若等閒', following, preceding))
        self.assertFalse(selection.quoted_neighbors('千錘萬擊出深山', '烈火焚燒若等閑', following, preceding))
        self.assertFalse(selection.one_character_apart('在河之舟', ['在河之洲']))

    def test_anthology_selects_complete_versions_with_short_lines(self):
        sources = Path(__file__).resolve().parents[2] / 'dlc/sources'
        neighbors, count = selection.anthology_index(sources, OriginalText())
        self.assertEqual(count, 45)
        text = ['一重山', '两重山', '山远天高烟水寒', '相思枫叶丹', '菊花开', '菊花残',
                '塞雁高飞人未还', '一帘风月闲']
        self.assertTrue(selection.anthology_match(text, neighbors))
        self.assertFalse(selection.anthology_match(text[:2], neighbors))
        self.assertFalse(selection.anthology_match(text[2:4] + ['甲乙丙丁', '戊己庚辛'], neighbors))

    def test_recurring_clause_needs_two_distinct_articles(self):
        def article(namespace, body):
            return f'<page><ns>{namespace}</ns><revision><text>{body}</text></revision></page>'
        first = article(0, '* 床前明月光。\n* 床前明月光。\n* 疑是地上霜。')
        second = article(0, '* 疑是地上霜。')
        talk = article(1, '* 床前明月光。')
        raw = bz2.compress(('<mediawiki>'+first+second+talk+'</mediawiki>').encode())
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'snapshot.xml.bz2'
            path.write_bytes(raw)
            with patch.object(selection, 'SNAPSHOT_SHA256', hashlib.sha256(raw).hexdigest()):
                recurring, _, count = selection.quotation_evidence(path, OriginalText())
        self.assertEqual(count, 2)
        self.assertEqual(recurring, {'疑是地上霜'})
