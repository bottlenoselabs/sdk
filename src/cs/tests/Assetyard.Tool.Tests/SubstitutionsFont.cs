// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.Assetyard.Tests;

internal static class SubstitutionsFont
{
    public const string TrueType = "Substitutions.ttf";
    public const string Cff = "Substitutions.otf";

    public const int F = 5;
    public const int I = 6;
    public const int L = 7;
    public const int LigatureFI = 12;
    public const int ContextualA = 13;
    public const int RingMark = 14;
    public const int LanguageL = 15;
    public const int ReverseC = 16;
    public const int DiscretionaryLigatureCC = 17;
    public const int StylisticB = 18;
    public const int LigatureFL = 19;
    public const int CharacterOfLigatureFL = 0xFB02;

    public static readonly int[] GlyphsWithoutCharacters = [LigatureFI, ContextualA, RingMark, LanguageL, ReverseC, DiscretionaryLigatureCC, StylisticB];

    public static string PathOf(string fileName)
    {
        return Path.Combine(AppContext.BaseDirectory, "Fonts", fileName);
    }

    public static byte[] Read(string fileName)
    {
        return File.ReadAllBytes(PathOf(fileName));
    }

    public static int FindTable(byte[] font, ReadOnlySpan<byte> tag)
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
