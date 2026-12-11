// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using static bottlenoselabs.Assetyard.Tests.SubstitutionsFont;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class GlyphSubstitutionsTests
{
    [Theory]
    [InlineData(TrueType)]
    [InlineData(Cff)]
    public void TheFeaturesThatAreOnByDefaultAddTheGlyphsTheyPutInPlaceOfOthers(string fileName)
    {
        var font = Read(fileName);
        var glyphs = GlyphsOf(font, " ABCfilÅ").Append(0).ToHashSet();

        var closedGlyphs = GlyphSubstitutions.Close(font, glyphs);

        int[] added = [LigatureFI, LigatureFL, ContextualA, RingMark, LanguageL, ReverseC];
        Assert.Equal(glyphs.Concat(added).Order(), closedGlyphs.Order());
    }

    [Fact]
    public void ALigatureNeedsTheGlyphsOfAllItsCharacters()
    {
        var font = Read(TrueType);

        Assert.DoesNotContain(LigatureFI, GlyphSubstitutions.Close(font, [F]));
        Assert.DoesNotContain(LigatureFI, GlyphSubstitutions.Close(font, [I]));
        Assert.Contains(LigatureFI, GlyphSubstitutions.Close(font, [F, I]));
        Assert.Equal([F, L, LanguageL, LigatureFL], GlyphSubstitutions.Close(font, [F, L]).Order());
    }

    [Fact]
    public void FeaturesThatAreOffByDefaultAddNothing()
    {
        var font = Read(TrueType);

        var closedGlyphs = GlyphSubstitutions.Close(font, GlyphsOf(font, "BCC"));

        Assert.DoesNotContain(DiscretionaryLigatureCC, closedGlyphs);
        Assert.DoesNotContain(StylisticB, closedGlyphs);
    }

    [Fact]
    public void AFontWithoutSubstitutionsKeepsItsGlyphs()
    {
        var font = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf"));

        Assert.Equal([0, 36, 37], GlyphSubstitutions.Close(font, [0, 36, 37]).Order());
    }

    [Fact]
    public void ADamagedTableIsRefused()
    {
        var font = Read(TrueType);
        var gsub = FindTable(font, "GSUB"u8);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(gsub + 8), ushort.MaxValue);

        var exception = Assert.Throws<InvalidDataException>(() => GlyphSubstitutions.Close(font, [F, I]));

        Assert.Contains("GSUB", exception.Message, StringComparison.Ordinal);
    }

    private static IEnumerable<int> GlyphsOf(byte[] font, string characters)
    {
        var glyphs = CharacterMap.Read(font);
        return characters.EnumerateRunes().Select(character => glyphs[character.Value]);
    }

    private static int FindTable(byte[] font, ReadOnlySpan<byte> tag)
    {
        var tableCount = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var i = 0; i < tableCount; i++)
        {
            var record = 12 + (i * 16);
            if (font.AsSpan(record, 4).SequenceEqual(tag))
            {
                return (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 8));
            }
        }

        throw new InvalidOperationException();
    }
}
