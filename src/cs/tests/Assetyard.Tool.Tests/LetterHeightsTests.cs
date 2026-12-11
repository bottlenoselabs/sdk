// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using static bottlenoselabs.Assetyard.Tests.SubstitutionsFont;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class LetterHeightsTests
{
    private const int TableVersion = 4;
    private const int TableVersionWithoutHeights = 1;

    private static readonly LetterHeights TopsOfHAndX = new(0.7f, 0.5f);

    [Theory]
    [InlineData(TrueType)]
    [InlineData(Cff)]
    public void TheHeightsAreTheOnesTheFontGives(string fileName)
    {
        var font = WithHeights(fileName, TableVersion, capHeight: 650, xHeight: 450);

        var heights = LetterHeights.Read(font, CharacterMap.Read(font));

        Assert.Equal(new LetterHeights(0.65f, 0.45f), heights);
    }

    [Theory]
    [InlineData(TrueType)]
    [InlineData(Cff)]
    public void HeightsThatTheFontLeavesAtZeroAreTheTopsOfHAndX(string fileName)
    {
        var font = WithHeights(fileName, TableVersion, capHeight: 0, xHeight: 0);

        var heights = LetterHeights.Read(font, CharacterMap.Read(font));

        Assert.Equal(TopsOfHAndX, heights);
    }

    [Theory]
    [InlineData(TrueType)]
    [InlineData(Cff)]
    public void AFontWhoseTableIsTooOldToHaveHeightsHasTheTopsOfHAndX(string fileName)
    {
        var font = WithHeights(fileName, TableVersionWithoutHeights, capHeight: 650, xHeight: 450);

        var heights = LetterHeights.Read(font, CharacterMap.Read(font));

        Assert.Equal(TopsOfHAndX, heights);
    }

    [Fact]
    public void WithoutHeightsOrAnHAndAnXTheHeightsAreZero()
    {
        var font = WithHeights(TrueType, TableVersion, capHeight: 0, xHeight: 0);

        var heights = LetterHeights.Read(font, new Dictionary<int, int>());

        Assert.Equal(default, heights);
    }

    [Fact]
    public void WhatIsntAFontHasNoHeights()
    {
        Assert.Equal(default, LetterHeights.Read("not a font"u8, new Dictionary<int, int>()));
    }

    private static byte[] WithHeights(
        string fileName,
        int version,
        int capHeight,
        int xHeight)
    {
        var font = Read(fileName);
        var table = FindTable(font, "OS/2"u8);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(table), (ushort)version);
        BinaryPrimitives.WriteInt16BigEndian(font.AsSpan(table + 86), (short)xHeight);
        BinaryPrimitives.WriteInt16BigEndian(font.AsSpan(table + 88), (short)capHeight);
        return font;
    }
}
