# Base dictionary sources

The general Chinese vocabulary and preset frequencies originate from the official [Weasel 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4) data package. The unchanged inputs are committed in `sources/base/`. `source-manifest.json` records their exact bytes and SHA256 values. Luna and essay retain their original authorship and LGPL-3.0 notices.

Existing Chinese source-code integrity repairs are recorded in `sources/quality/dictionary-integrity.json`, with public reading references. The generator checks the original rows and retains existing canonical rows when removing erroneous duplicates. These repairs do not change corpus frequencies.

## Chinese whole-word readings

The Chinese scheme specifies 8,738 readings for 8,519 words already in `sources/base/essay.txt`. The section headed `Whole-word readings` in [cn_stellae.dict.yaml](../../config/pc/cn_stellae.dict.yaml) supplies the syllables at dictionary build time. The same rows feed both profiles. Preset frequencies apply except for the alternative `xing ye` reading of 行業, which starts at weight 1. For example, 明朝 has two entries, `ming chao` and `ming zhao`. The spelling rules accept `minchao` and `minzhao` respectively.

Readings were checked against whole words and shorter expressions in context. The references include [CC-CEDICT](https://cc-cedict.org/), [pypinyin 0.55.0](https://pypi.org/project/pypinyin/0.55.0/), [phrase-pinyin-data](https://github.com/mozillazg/phrase-pinyin-data/blob/master/large_pinyin.txt) (blob `acca128f25355ffde27e7b6780fd9e3d62bbce64`), [Rime Ice](https://github.com/iDvel/rime-ice/blob/main/cn_dicts/base.dict.yaml) (blob `46f83298634f10db42e197457430f32ae0df24e8`), [McBopomofo](https://github.com/openvanilla/McBopomofo/blob/master/Source/Data/BPMFMappings.txt) (blob `7367616d221679fdd78b8018b64d3c531847a90f`) and [the structured edition of 《重編國語辭典修訂本》](https://github.com/g0v/moedict-data/blob/master/dict-revised.json.xz). See the dictionary entries for [行業](https://dict.revised.moe.edu.tw/dictView.jsp?ID=82251&la=0&powerMode=0), [明朝](https://dict.revised.moe.edu.tw/dictView.jsp?ID=32447&la=0&powerMode=0) and [三省](https://dict.revised.moe.edu.tw/dictView.jsp?ID=144703&la=0&powerMode=0).

## English vocabulary

The English core uses [SymSpell v6.7.3](https://github.com/wolfgarbe/SymSpell/blob/2ac2df1d01c99711162c4c38a191e522ed4b29c7/SymSpell/frequency_dictionary_en_82_765.txt), commit `2ac2df1d01c99711162c4c38a191e522ed4b29c7`. Its 82,834 input rows retain their original counts, apart from the recorded malformed source-spelling exclusion. The source combines Google Books Ngram and SCOWL. Exact historical corpus slices and the full upstream filtering pipeline are not reconstructed by this repository.

Both profiles give `墨芯` (`mo xin`) an initial weight of 800 so it appears on the first page for `moxin` with an empty user dictionary. The English entry `stellae` keeps its initial weight of 1. Both entries follow the usual ranking and learning rules.

English canonical forms and aliases are generated systematically from the complete fixed [Ice extension source](https://github.com/iDvel/rime-ice/blob/da1fbe602e38f26db846fa10120ee64c2b0324c0/en_dicts/en_ext.dict.yaml). The existing spelling algebra handles digits and symbols. Native word identities remain shared between aliases and core words when applicable.

Case-collision evidence uses the complete SCOWL 2020.12.07 archive, exact original-case membership in the cumulative `english`、`american` and `british` word lists through size 80. Absence is treated as unconfirmed rather than linguistically invalid. The full SCOWL notices accompany the source.

`scripts/data/rebuild_base.py` verifies fixed inputs, applies the code/spelling integrity records, generates both profiles and rebuilds their prefix-delete indexes. `sources/base-build.json` records aggregate output counts. No input behavior is inferred from frequency-table order.

The compact model is unchanged; see [model sources](luna-compact-model-sources.md). [English notices](english-core-sources.md) | [License index](../../THIRD_PARTY_NOTICES.md)
