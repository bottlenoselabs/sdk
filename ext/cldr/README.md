# CLDR plural rules

Unicode's rules for which form of a word goes with a number, in each language: such as `one` for 1 and `other` for 2 in English, and `one`, `few` and `many` in Polish. Assetyard cooks a language's rules into the game's texts, so that `{count, plural, ...}` picks the right form.

`plurals.json` and `ordinals.json` are copied unchanged from `cldr-json/cldr-core/supplemental/` in [cldr-json](https://github.com/unicode-org/cldr-json) release `49.0.0`, and `LICENSE.txt` from its `LICENSE`. They're under the Unicode License V3.

Games run with `InvariantGlobalization`, which leaves out ICU and its copy of these rules, so Assetyard carries its own.
