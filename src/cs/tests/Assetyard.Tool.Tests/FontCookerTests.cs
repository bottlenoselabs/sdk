// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class FontCookerTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf");

    [Fact]
    public void CharacterMapHasTheFontsGlyphs()
    {
        var glyphs = CharacterMap.Read(File.ReadAllBytes(FontPath));

        Assert.Equal(19, glyphs['0']);
        Assert.Equal(36, glyphs['A']);
        Assert.Equal(169, glyphs['é']);
        Assert.Equal(209, glyphs['€']);
        Assert.False(glyphs.ContainsKey('Ā'));
    }

    [Fact]
    public void CharacterMapRefusesWhatItCantRead()
    {
        var collection = Assert.Throws<InvalidDataException>(() => CharacterMap.Read("ttcf\0\u0002\0\0"u8));
        Assert.Contains(".ttc", collection.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => CharacterMap.Read("not a font"u8));
        Assert.Throws<InvalidDataException>(() => CharacterMap.Read(File.ReadAllBytes(FontPath).AsSpan(0, 100)));
    }

    [Fact]
    public void SettingsAreNamedAfterTheWholeFontFile()
    {
        Assert.True(FontCooker.IsSettings(Path.Combine("Fonts", "Title.ttf.json")));
        Assert.True(FontCooker.IsSettings(Path.Combine("Fonts", "Title.otf.json")));
        Assert.False(FontCooker.IsSettings(Path.Combine("Fonts", "Title.json")));
        Assert.False(FontCooker.IsSettings(Path.Combine("Fonts", "Title.font.json")));
        Assert.Equal(FontPath, FontCooker.GetFontOfSettings(FontPath + ".json"));
    }

    [Fact]
    public void FontFileReadsWhatItWrites()
    {
        var pixels = Enumerable.Range(0, 4 * 2 * 4).Select(value => (byte)value).ToArray();
        var glyphs = new[]
        {
            new FontFile.Glyph(0, 0x10FFFF, default, default, default),
            new FontFile.Glyph(36, 'A', default, new FontFile.Bounds(-0.1f, -0.8f, 0.7f, 0.1f), new FontFile.Bounds(0.5f, 0.5f, 3.5f, 1.5f)),
            new FontFile.Glyph(212, FontFile.NoCharacter, new FontFile.BitmapOffset(-3, 700), new FontFile.Bounds(0, -0.7f, 0.5f, 0), new FontFile.Bounds(1, 0, 2, 1))
        };
        FontFile.CharacterRange[] characters = [new(0x20, 0x7E), new(0x20AC, 0x20AC)];
        var written = new FontFile(16, 48, 0.7f, 0.5f, 4, 2, glyphs, characters, new byte[] { 1, 2, 3 }, pixels);
        using var stream = new MemoryStream();
        written.Write(stream);

        Assert.True(FontFile.TryRead(stream.ToArray(), out var read, out var error), error);

        Assert.Equal((16f, 48f, 4, 2), (read.DistanceRange, read.Size, read.AtlasWidth, read.AtlasHeight));
        Assert.Equal((0.7f, 0.5f), (read.CapHeight, read.XHeight));
        Assert.Equal(glyphs, read.Glyphs);
        Assert.Equal(characters, read.Characters);
        Assert.Equal(new byte[] { 1, 2, 3 }, read.Font.ToArray());
        Assert.Equal(pixels, read.AtlasPixels.ToArray());
        Assert.True(read.Glyphs[0].AtlasBounds.IsEmpty);
        Assert.False(FontFile.TryRead("SHDR"u8.ToArray(), out _, out _));
        Assert.False(FontFile.TryRead(stream.ToArray().AsMemory(0, 30), out _, out _));
    }

    [Theory]
    [InlineData(0x41, 0x40)]
    [InlineData(0x7E, 0x20AC)]
    [InlineData(0x110000, 0x110000)]
    public void FontFileRefusesCharactersOutOfOrder(int first, int last)
    {
        FontFile.CharacterRange[] characters = [new(0x20, 0x7E), new(first, last)];
        var written = new FontFile(16, 48, 0.7f, 0.5f, 1, 1, [], characters, new byte[] { 1 }, new byte[4]);
        using var stream = new MemoryStream();
        written.Write(stream);

        Assert.False(FontFile.TryRead(stream.ToArray(), out _, out var error));
        Assert.Equal("The cooked font is damaged.", error);
    }

    [Theory]
    [InlineData(-0.1f, 0.5f)]
    [InlineData(0.7f, float.NaN)]
    [InlineData(float.PositiveInfinity, 0.5f)]
    public void FontFileRefusesHeightsThatArentHeights(float capHeight, float xHeight)
    {
        var written = new FontFile(16, 48, capHeight, xHeight, 1, 1, [], [], new byte[] { 1 }, new byte[4]);
        using var stream = new MemoryStream();
        written.Write(stream);

        Assert.False(FontFile.TryRead(stream.ToArray(), out _, out var error));
        Assert.Equal("The cooked font is damaged.", error);
    }

    [Fact]
    public void CharactersAreKeptAsRanges()
    {
        Assert.Equal(
            [new FontFile.CharacterRange(1, 3), new FontFile.CharacterRange(5, 5), new FontFile.CharacterRange(7, 8)],
            FontCooker.ToRanges([8, 5, 1, 2, 3, 3, 7]));
        Assert.Empty(FontCooker.ToRanges([]));
    }

    [Fact]
    public void FlawsAreWhereTheDistancesDisagreeByMoreThanAPixel()
    {
        var pixels = new byte[3 * 3 * 4];
        var bounds = new FontFile.Bounds(0.5f, 0.5f, 2.5f, 2.5f);
        Assert.False(FontCooker.HasFlaws(pixels, 3, bounds, 16));

        pixels.AsSpan(4 * 4, 3).Fill(255);
        Assert.True(FontCooker.HasFlaws(pixels, 3, bounds, 16));

        for (var i = 0; i < 9; i++)
        {
            pixels[(i * 4) + 3] = 120;
        }

        pixels.AsSpan(4 * 4, 3).Fill(136);
        Assert.False(FontCooker.HasFlaws(pixels, 3, bounds, 16));
    }

    [Fact]
    public void CooksAFont()
    {
        var toolName = OperatingSystem.IsWindows() ? "msdf-atlas-gen.exe" : "msdf-atlas-gen";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, "msdf-atlas-gen", toolName)),
            "Needs msdf-atlas-gen: run ext/build-msdf.sh");
        var folder = Directory.CreateTempSubdirectory("assetyard-tests-");
        try
        {
            var rawPath = Path.Combine(folder.FullName, "Assets", "Raw", "Fonts", "Future.ttf");
            Directory.CreateDirectory(Path.GetDirectoryName(rawPath)!);
            File.Copy(FontPath, rawPath);
            File.WriteAllText(rawPath + ".json", """{ "characters": "€\nĀ" }""");
            var project = Assert.Single(AssetProject.FindAll(folder.FullName));

            Assert.True(FontCooker.Cook(project, rawPath));
            var cookedPath = Path.Combine(folder.FullName, "Assets", "Cooked", "Fonts", "Future.font");
            Assert.True(FontFile.TryRead(File.ReadAllBytes(cookedPath), out var font, out var error), error);
            Assert.Null(FontCooker.Cook(project, rawPath));

            Assert.Equal((16f, 48f), (font.DistanceRange, font.Size));
            Assert.Equal((640 / 1024f, 640 / 1024f), (font.CapHeight, font.XHeight));
            Assert.Equal(File.ReadAllBytes(FontPath), font.Font.ToArray());
            Assert.Equal(font.AtlasWidth * font.AtlasHeight * 4, font.AtlasPixels.Length);
            var glyphs = font.Glyphs.ToDictionary(glyph => glyph.Index);
            Assert.Contains(0, glyphs.Keys);
            Assert.True(glyphs[CharacterMap.Read(File.ReadAllBytes(FontPath))[' ']].AtlasBounds.IsEmpty);
            var a = glyphs[36];
            Assert.Equal('A', a.Character);
            Assert.Equal(0x10FFFF, glyphs[0].Character);
            Assert.False(a.AtlasBounds.IsEmpty);
            Assert.True(a.PlaneBounds.Top < 0 && a.PlaneBounds.Bottom > 0, "A stands on the baseline, with y down");
            Assert.Contains(209, glyphs.Keys);
            Assert.True(CanDraw(font, 'A'));
            Assert.True(CanDraw(font, 'é'));
            Assert.True(CanDraw(font, '€'));
            Assert.False(CanDraw(font, 'Ů'));
            Assert.False(CanDraw(font, 'Ā'));
            Assert.False(CanDraw(font, 0x10FFFF));
            Assert.Equal(glyphs.Count - 1, font.Characters.Sum(range => range.Last - range.First + 1));

            var pixels = font.AtlasPixels.Span;
            var middleOfLeg = Pixel(pixels, font.AtlasWidth, (int)a.AtlasBounds.Left + 10, (int)((a.AtlasBounds.Top + a.AtlasBounds.Bottom) / 2));
            var corner = Pixel(pixels, font.AtlasWidth, (int)a.AtlasBounds.Left, (int)a.AtlasBounds.Top);
            Assert.True(middleOfLeg[3] > 128, $"Alpha in A's leg is {middleOfLeg[3]}");
            Assert.True(corner[3] < 128, $"Alpha in the corner of A's rectangle is {corner[3]}");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void CooksTheGlyphsThatTheFontPutsInPlaceOfOthers()
    {
        var toolName = OperatingSystem.IsWindows() ? "msdf-atlas-gen.exe" : "msdf-atlas-gen";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, "msdf-atlas-gen", toolName)),
            "Needs msdf-atlas-gen: run ext/build-msdf.sh");
        var folder = Directory.CreateTempSubdirectory("assetyard-tests-");
        try
        {
            var rawPath = Path.Combine(folder.FullName, "Assets", "Raw", "Fonts", SubstitutionsFont.TrueType);
            Directory.CreateDirectory(Path.GetDirectoryName(rawPath)!);
            File.Copy(SubstitutionsFont.PathOf(SubstitutionsFont.TrueType), rawPath);
            var project = Assert.Single(AssetProject.FindAll(folder.FullName));

            Assert.True(FontCooker.Cook(project, rawPath));
            var cookedPath = Path.Combine(folder.FullName, "Assets", "Cooked", "Fonts", "Substitutions.font");
            Assert.True(FontFile.TryRead(File.ReadAllBytes(cookedPath), out var font, out var error), error);

            var glyphs = font.Glyphs.ToDictionary(glyph => glyph.Index);
            int[] withoutCharacters = [SubstitutionsFont.LigatureFI, SubstitutionsFont.ContextualA, SubstitutionsFont.RingMark, SubstitutionsFont.LanguageL, SubstitutionsFont.ReverseC];
            var offsets = GlyphOffsets.Read(SubstitutionsFont.Read(SubstitutionsFont.TrueType), withoutCharacters);
            Assert.All(withoutCharacters, index =>
            {
                Assert.Equal(FontFile.NoCharacter, glyphs[index].Character);
                Assert.Equal(offsets[index], glyphs[index].BitmapOffset);
                Assert.False(glyphs[index].AtlasBounds.IsEmpty);
            });
            Assert.Equal(SubstitutionsFont.CharacterOfLigatureFL, glyphs[SubstitutionsFont.LigatureFL].Character);
            Assert.True(CanDraw(font, SubstitutionsFont.CharacterOfLigatureFL));
            Assert.DoesNotContain(SubstitutionsFont.DiscretionaryLigatureCC, glyphs.Keys);
            Assert.DoesNotContain(SubstitutionsFont.StylisticB, glyphs.Keys);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static bool CanDraw(FontFile font, int character)
    {
        return font.Characters.Any(range => range.First <= character && character <= range.Last);
    }

    private static ReadOnlySpan<byte> Pixel(
        ReadOnlySpan<byte> pixels,
        int atlasWidth,
        int x,
        int y)
    {
        return pixels.Slice(((y * atlasWidth) + x) * 4, 4);
    }
}
