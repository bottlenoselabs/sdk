// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Cooking fonts: which glyph each character is, the cooked file, and finding glyphs whose multi-channel distance has flaws.
/// </summary>
public sealed class FontCookerTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf");

    [Fact]
    public void CharacterMapHasTheFontsGlyphs()
    {
        var glyphs = CharacterMap.Read(File.ReadAllBytes(FontPath));

        // The numbers that msdf-atlas-gen also finds for these characters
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
        // A font that ends before its tables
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
            new FontFile.Glyph(0, 0x10FFFF, default, default),
            new FontFile.Glyph(36, 'A', new FontFile.Bounds(-0.1f, -0.8f, 0.7f, 0.1f), new FontFile.Bounds(0.5f, 0.5f, 3.5f, 1.5f))
        };
        var written = new FontFile(16, 48, 4, 2, glyphs, new byte[] { 1, 2, 3 }, pixels);
        using var stream = new MemoryStream();
        written.Write(stream);

        var read = FontFile.Read(stream.ToArray());

        Assert.Equal((16f, 48f, 4, 2), (read.DistanceRange, read.Size, read.AtlasWidth, read.AtlasHeight));
        Assert.Equal(glyphs, read.Glyphs);
        Assert.Equal(new byte[] { 1, 2, 3 }, read.Font.ToArray());
        Assert.Equal(pixels, read.AtlasPixels.ToArray());
        Assert.True(read.Glyphs[0].AtlasBounds.IsEmpty);
        Assert.Throws<InvalidDataException>(() => FontFile.Read("SHDR"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => FontFile.Read(stream.ToArray().AsSpan(0, 30).ToArray()));
    }

    [Fact]
    public void FlawsAreWhereTheDistancesDisagreeByMoreThanAPixel()
    {
        // 3 × 3 pixels: the plain distance in alpha says all of it is far outside the glyph
        var pixels = new byte[3 * 3 * 4];
        var bounds = new FontFile.Bounds(0.5f, 0.5f, 2.5f, 2.5f);
        Assert.False(FontCooker.HasFlaws(pixels, 3, bounds, 16));

        // The multi-channel distance says that the middle is inside it
        pixels.AsSpan(4 * 4, 3).Fill(255);
        Assert.True(FontCooker.HasFlaws(pixels, 3, bounds, 16));

        // Near the edge, they may disagree a little: there, sharp corners differ from round ones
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
            var font = FontFile.Read(File.ReadAllBytes(cookedPath));
            // Cooked again, it's the same
            Assert.Null(FontCooker.Cook(project, rawPath));

            Assert.Equal((16f, 48f), (font.DistanceRange, font.Size));
            Assert.Equal(File.ReadAllBytes(FontPath), font.Font.ToArray());
            Assert.Equal(font.AtlasWidth * font.AtlasHeight * 4, font.AtlasPixels.Length);
            var glyphs = font.Glyphs.ToDictionary(glyph => glyph.Index);
            // Glyph 0, for characters the font doesn't have; a space, which has nothing to draw; A; and € from the settings
            Assert.Contains(0, glyphs.Keys);
            Assert.True(glyphs[CharacterMap.Read(File.ReadAllBytes(FontPath))[' ']].AtlasBounds.IsEmpty);
            var a = glyphs[36];
            Assert.Equal('A', a.Character);
            // Glyph 0's character is one the font doesn't have
            Assert.Equal(0x10FFFF, glyphs[0].Character);
            Assert.False(a.AtlasBounds.IsEmpty);
            Assert.True(a.PlaneBounds.Top < 0 && a.PlaneBounds.Bottom > 0, "A stands on the baseline, with y down");
            Assert.Contains(209, glyphs.Keys);

            // In the middle of A's left leg, it's inside the glyph; in the corner of its rectangle, outside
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

    private static ReadOnlySpan<byte> Pixel(
        ReadOnlySpan<byte> pixels,
        int atlasWidth,
        int x,
        int y)
    {
        return pixels.Slice(((y * atlasWidth) + x) * 4, 4);
    }
}
