// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Frozen;
using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal static class GlyphSubstitutions
{
    private const int NoRequiredFeature = 0xFFFF;
    private const int SingleType = 1;
    private const int MultipleType = 2;
    private const int AlternateType = 3;
    private const int LigatureType = 4;
    private const int ContextType = 5;
    private const int ChainedContextType = 6;
    private const int ExtensionType = 7;
    private const int ReverseChainedSingleType = 8;

    private static readonly FrozenSet<uint> DefaultFeatures = new[]
    {
        "abvf", "abvs", "akhn", "blwf", "blws", "calt", "ccmp", "cfar", "cjct", "clig", "cswh", "dnom", "fin2", "fin3", "fina",
        "frac", "half", "haln", "init", "isol", "liga", "ljmo", "locl", "ltra", "ltrm", "med2", "medi", "mset", "nukt", "numr",
        "pref", "pres", "pstf", "psts", "rand", "rclt", "rkrf", "rlig", "rphf", "rtla", "rtlm", "rvrn", "stch", "tjmo", "vatu",
        "vert", "vjmo"
    }.Select(ToTag).ToFrozenSet();

    public static HashSet<int> Close(ReadOnlySpan<byte> font, IEnumerable<int> glyphs)
    {
        var closedGlyphs = new HashSet<int>(glyphs);
        if (!TryFind(font, "GSUB"u8, out var gsub))
        {
            return closedGlyphs;
        }

        try
        {
            var glyphCount = ReadUInt16(Find(font, "maxp"u8), 4);
            var lookupList = ReadUInt16(gsub, 8);
            var lookupCount = ReadUInt16(gsub, lookupList);
            var closure = new Closure(closedGlyphs, FindLookups(gsub, lookupCount), glyphCount, lookupCount);
            do
            {
                closure.IsChanged = false;
                foreach (var lookup in closure.Lookups.ToArray())
                {
                    ApplyLookup(gsub, lookupList, lookup, closure);
                }
            }
            while (closure.IsChanged);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidDataException("The font's table of glyph substitutions (GSUB) is damaged.", exception);
        }

        return closedGlyphs;
    }

    private static uint ToTag(string tag)
    {
        return ((uint)tag[0] << 24) | ((uint)tag[1] << 16) | ((uint)tag[2] << 8) | tag[3];
    }

    private static HashSet<int> FindLookups(ReadOnlySpan<byte> gsub, int lookupCount)
    {
        var featureList = ReadUInt16(gsub, 6);
        var featureCount = ReadUInt16(gsub, featureList);
        var features = new HashSet<int>();
        for (var i = 0; i < featureCount; i++)
        {
            if (DefaultFeatures.Contains(ReadUInt32(gsub, featureList + 2 + (i * 6))))
            {
                features.Add(i);
            }
        }

        AddRequiredFeatures(gsub, ReadUInt16(gsub, 4), featureCount, features);
        var lookups = new HashSet<int>();
        foreach (var feature in features)
        {
            AddFeatureLookups(gsub, featureList + ReadUInt16(gsub, featureList + 2 + (feature * 6) + 4), lookupCount, lookups);
        }

        var isVersion11 = ReadUInt16(gsub, 2) >= 1;
        if (isVersion11 && ReadOffset32(gsub, 10) is var featureVariations and > 0)
        {
            AddFeatureVariationLookups(gsub, featureVariations, features, lookupCount, lookups);
        }

        return lookups;
    }

    private static void AddRequiredFeatures(
        ReadOnlySpan<byte> gsub,
        int scriptList,
        int featureCount,
        HashSet<int> features)
    {
        var scriptCount = ReadUInt16(gsub, scriptList);
        for (var i = 0; i < scriptCount; i++)
        {
            var script = scriptList + ReadUInt16(gsub, scriptList + 2 + (i * 6) + 4);
            var defaultLanguage = ReadUInt16(gsub, script);
            if (defaultLanguage != 0)
            {
                AddRequiredFeature(gsub, script + defaultLanguage, featureCount, features);
            }

            var languageCount = ReadUInt16(gsub, script + 2);
            for (var j = 0; j < languageCount; j++)
            {
                AddRequiredFeature(gsub, script + ReadUInt16(gsub, script + 4 + (j * 6) + 4), featureCount, features);
            }
        }
    }

    private static void AddRequiredFeature(
        ReadOnlySpan<byte> gsub,
        int language,
        int featureCount,
        HashSet<int> features)
    {
        var requiredFeature = ReadUInt16(gsub, language + 2);
        if (requiredFeature != NoRequiredFeature && requiredFeature < featureCount)
        {
            features.Add(requiredFeature);
        }
    }

    private static void AddFeatureLookups(
        ReadOnlySpan<byte> gsub,
        int feature,
        int lookupCount,
        HashSet<int> lookups)
    {
        var count = ReadUInt16(gsub, feature + 2);
        for (var i = 0; i < count; i++)
        {
            var lookup = ReadUInt16(gsub, feature + 4 + (i * 2));
            if (lookup < lookupCount)
            {
                lookups.Add(lookup);
            }
        }
    }

    private static void AddFeatureVariationLookups(
        ReadOnlySpan<byte> gsub,
        int featureVariations,
        HashSet<int> features,
        int lookupCount,
        HashSet<int> lookups)
    {
        var recordCount = ReadOffset32(gsub, featureVariations + 4);
        for (var i = 0; i < recordCount; i++)
        {
            var substitutions = featureVariations + ReadOffset32(gsub, featureVariations + 8 + (i * 8) + 4);
            var substitutionCount = ReadUInt16(gsub, substitutions + 4);
            for (var j = 0; j < substitutionCount; j++)
            {
                var record = substitutions + 6 + (j * 6);
                if (features.Contains(ReadUInt16(gsub, record)))
                {
                    AddFeatureLookups(gsub, substitutions + ReadOffset32(gsub, record + 2), lookupCount, lookups);
                }
            }
        }
    }

    private static void ApplyLookup(
        ReadOnlySpan<byte> gsub,
        int lookupList,
        int lookupIndex,
        Closure closure)
    {
        var lookup = lookupList + ReadUInt16(gsub, lookupList + 2 + (lookupIndex * 2));
        var type = ReadUInt16(gsub, lookup);
        var subtableCount = ReadUInt16(gsub, lookup + 4);
        for (var i = 0; i < subtableCount; i++)
        {
            ApplySubtable(gsub, lookup + ReadUInt16(gsub, lookup + 6 + (i * 2)), type, closure);
        }
    }

    private static void ApplySubtable(
        ReadOnlySpan<byte> gsub,
        int subtable,
        int type,
        Closure closure)
    {
        switch (type)
        {
            case SingleType:
                ApplySingle(gsub, subtable, closure);
                break;
            case MultipleType or AlternateType:
                ApplySequences(gsub, subtable, closure);
                break;
            case LigatureType:
                ApplyLigatures(gsub, subtable, closure);
                break;
            case ContextType:
                FollowContext(gsub, subtable, closure);
                break;
            case ChainedContextType:
                FollowChainedContext(gsub, subtable, closure);
                break;
            case ExtensionType:
                var extensionType = ReadUInt16(gsub, subtable + 2);
                if (extensionType != ExtensionType)
                {
                    ApplySubtable(gsub, subtable + ReadOffset32(gsub, subtable + 4), extensionType, closure);
                }

                break;
            case ReverseChainedSingleType:
                ApplyReverseChainedSingle(gsub, subtable, closure);
                break;
        }
    }

    private static void ApplySingle(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var format = ReadUInt16(gsub, subtable);
        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        if (format == 1)
        {
            var delta = ReadInt16(gsub, subtable + 4);
            foreach (var glyph in coverage.Where(closure.Has))
            {
                closure.Add((glyph + delta) & 0xFFFF);
            }

            return;
        }

        var count = Math.Min(ReadUInt16(gsub, subtable + 4), coverage.Count);
        for (var i = 0; i < count; i++)
        {
            if (closure.Has(coverage[i]))
            {
                closure.Add(ReadUInt16(gsub, subtable + 6 + (i * 2)));
            }
        }
    }

    private static void ApplySequences(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        var count = Math.Min(ReadUInt16(gsub, subtable + 4), coverage.Count);
        for (var i = 0; i < count; i++)
        {
            if (!closure.Has(coverage[i]))
            {
                continue;
            }

            var sequence = subtable + ReadUInt16(gsub, subtable + 6 + (i * 2));
            var glyphCount = ReadUInt16(gsub, sequence);
            for (var j = 0; j < glyphCount; j++)
            {
                closure.Add(ReadUInt16(gsub, sequence + 2 + (j * 2)));
            }
        }
    }

    private static void ApplyLigatures(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        var count = Math.Min(ReadUInt16(gsub, subtable + 4), coverage.Count);
        for (var i = 0; i < count; i++)
        {
            if (!closure.Has(coverage[i]))
            {
                continue;
            }

            var ligatureSet = subtable + ReadUInt16(gsub, subtable + 6 + (i * 2));
            var ligatureCount = ReadUInt16(gsub, ligatureSet);
            for (var j = 0; j < ligatureCount; j++)
            {
                var ligature = ligatureSet + ReadUInt16(gsub, ligatureSet + 2 + (j * 2));
                var componentCount = ReadUInt16(gsub, ligature + 2);
                var hasComponents = true;
                for (var k = 1; k < componentCount && hasComponents; k++)
                {
                    hasComponents = closure.Has(ReadUInt16(gsub, ligature + 4 + ((k - 1) * 2)));
                }

                if (hasComponents)
                {
                    closure.Add(ReadUInt16(gsub, ligature));
                }
            }
        }
    }

    private static void FollowContext(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var format = ReadUInt16(gsub, subtable);
        if (format == 3)
        {
            var glyphCount = ReadUInt16(gsub, subtable + 2);
            if (glyphCount > 0 && closure.HasAny(ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 6))))
            {
                AddNestedLookups(gsub, subtable + 6 + (glyphCount * 2), ReadUInt16(gsub, subtable + 4), closure);
            }

            return;
        }

        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        var isClassBased = format == 2;
        var setCount = ReadUInt16(gsub, subtable + (isClassBased ? 6 : 4));
        var sets = subtable + (isClassBased ? 8 : 6);
        if (!closure.HasAny(coverage))
        {
            return;
        }

        for (var i = 0; i < setCount; i++)
        {
            var setOffset = ReadUInt16(gsub, sets + (i * 2));
            if (setOffset == 0 || (!isClassBased && (i >= coverage.Count || !closure.Has(coverage[i]))))
            {
                continue;
            }

            var ruleSet = subtable + setOffset;
            var ruleCount = ReadUInt16(gsub, ruleSet);
            for (var j = 0; j < ruleCount; j++)
            {
                var rule = ruleSet + ReadUInt16(gsub, ruleSet + 2 + (j * 2));
                var inputCount = ReadUInt16(gsub, rule);
                var recordCount = ReadUInt16(gsub, rule + 2);
                AddNestedLookups(gsub, rule + 4 + (Math.Max(inputCount - 1, 0) * 2), recordCount, closure);
            }
        }
    }

    private static void FollowChainedContext(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var format = ReadUInt16(gsub, subtable);
        if (format == 3)
        {
            var backtrackCount = ReadUInt16(gsub, subtable + 2);
            var input = subtable + 4 + (backtrackCount * 2);
            var inputCount = ReadUInt16(gsub, input);
            var lookahead = input + 2 + (inputCount * 2);
            var lookaheadCount = ReadUInt16(gsub, lookahead);
            var records = lookahead + 2 + (lookaheadCount * 2);
            if (inputCount > 0 && closure.HasAny(ReadCoverage(gsub, subtable + ReadUInt16(gsub, input + 2))))
            {
                AddNestedLookups(gsub, records + 2, ReadUInt16(gsub, records), closure);
            }

            return;
        }

        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        var isClassBased = format == 2;
        var setCount = ReadUInt16(gsub, subtable + (isClassBased ? 10 : 4));
        var sets = subtable + (isClassBased ? 12 : 6);
        if (!closure.HasAny(coverage))
        {
            return;
        }

        for (var i = 0; i < setCount; i++)
        {
            var setOffset = ReadUInt16(gsub, sets + (i * 2));
            if (setOffset == 0 || (!isClassBased && (i >= coverage.Count || !closure.Has(coverage[i]))))
            {
                continue;
            }

            var ruleSet = subtable + setOffset;
            var ruleCount = ReadUInt16(gsub, ruleSet);
            for (var j = 0; j < ruleCount; j++)
            {
                var rule = ruleSet + ReadUInt16(gsub, ruleSet + 2 + (j * 2));
                var input = rule + 2 + (ReadUInt16(gsub, rule) * 2);
                var lookahead = input + 2 + (Math.Max(ReadUInt16(gsub, input) - 1, 0) * 2);
                var records = lookahead + 2 + (ReadUInt16(gsub, lookahead) * 2);
                AddNestedLookups(gsub, records + 2, ReadUInt16(gsub, records), closure);
            }
        }
    }

    private static void ApplyReverseChainedSingle(
        ReadOnlySpan<byte> gsub,
        int subtable,
        Closure closure)
    {
        var coverage = ReadCoverage(gsub, subtable + ReadUInt16(gsub, subtable + 2));
        var backtrackCount = ReadUInt16(gsub, subtable + 4);
        var lookahead = subtable + 6 + (backtrackCount * 2);
        var substitutes = lookahead + 2 + (ReadUInt16(gsub, lookahead) * 2);
        var count = Math.Min(ReadUInt16(gsub, substitutes), coverage.Count);
        for (var i = 0; i < count; i++)
        {
            if (closure.Has(coverage[i]))
            {
                closure.Add(ReadUInt16(gsub, substitutes + 2 + (i * 2)));
            }
        }
    }

    private static void AddNestedLookups(
        ReadOnlySpan<byte> gsub,
        int records,
        int recordCount,
        Closure closure)
    {
        for (var i = 0; i < recordCount; i++)
        {
            closure.AddLookup(ReadUInt16(gsub, records + (i * 4) + 2));
        }
    }

    private static List<int> ReadCoverage(ReadOnlySpan<byte> gsub, int coverage)
    {
        var format = ReadUInt16(gsub, coverage);
        var glyphs = new List<int>();
        if (format == 1)
        {
            var count = ReadUInt16(gsub, coverage + 2);
            for (var i = 0; i < count; i++)
            {
                glyphs.Add(ReadUInt16(gsub, coverage + 4 + (i * 2)));
            }
        }
        else if (format == 2)
        {
            var rangeCount = ReadUInt16(gsub, coverage + 2);
            for (var i = 0; i < rangeCount; i++)
            {
                var first = ReadUInt16(gsub, coverage + 4 + (i * 6));
                var last = ReadUInt16(gsub, coverage + 6 + (i * 6));
                for (var glyph = first; glyph <= last; glyph++)
                {
                    glyphs.Add(glyph);
                }
            }
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(coverage));
        }

        return glyphs;
    }

    private sealed class Closure(
        HashSet<int> glyphs,
        HashSet<int> lookups,
        int glyphCount,
        int lookupCount)
    {
        public HashSet<int> Lookups { get; } = lookups;

        public bool IsChanged { get; set; }

        public bool Has(int glyph)
        {
            return glyphs.Contains(glyph);
        }

        public bool HasAny(List<int> coverage)
        {
            return coverage.Exists(glyphs.Contains);
        }

        public void Add(int glyph)
        {
            if (glyph < glyphCount && glyphs.Add(glyph))
            {
                IsChanged = true;
            }
        }

        public void AddLookup(int lookup)
        {
            if (lookup < lookupCount && Lookups.Add(lookup))
            {
                IsChanged = true;
            }
        }
    }
}
