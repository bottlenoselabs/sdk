// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Cooking images with settings into textures: what the settings say, the textures' formats and mipmaps, and what's refused. Compressing
///     them needs bc7enc next to the tests (ext/build-bc7enc.sh), and is skipped without it.
/// </summary>
public sealed class TextureCookerTests
{
    [Fact]
    public void SettingsAreNamedAfterTheWholeImageFile()
    {
        Assert.True(TextureCooker.IsSettings(Path.Combine("Textures", "Rock.png.json")));
        Assert.True(TextureCooker.IsSettings(Path.Combine("Textures", "Rock.PNG.json")));
        Assert.True(TextureCooker.IsSettings(Path.Combine("Textures", "Rock.jpg.json")));
        Assert.False(TextureCooker.IsSettings(Path.Combine("Textures", "Rock.json")));
        Assert.False(TextureCooker.IsSettings(Path.Combine("Textures", "Rock.texture.json")));
        Assert.False(TextureCooker.IsSettings(Path.Combine("Fonts", "Title.ttf.json")));
        // Editors' hidden files aren't images
        Assert.False(TextureCooker.IsSettings(Path.Combine("Textures", ".Rock.png.json")));
        Assert.False(TextureCooker.IsImage(Path.Combine("Textures", ".Rock.png")));

        using var project = new TestProject();
        var rawPath = project.WriteImage("Rock.png", 4, 4, new TestRandom(1));
        Assert.False(TextureCooker.HasSettings(rawPath));
        Assert.Null(TextureCooker.GetImageOfSettings(Path.Combine(project.RawFolder, "Missing.png.json")));
        File.WriteAllText(rawPath + ".json", "{}");
        Assert.True(TextureCooker.HasSettings(rawPath));
        Assert.Equal(rawPath, TextureCooker.GetImageOfSettings(rawPath + ".json"));
    }

    [Fact]
    public void CooksImagesWithoutCompressingThem()
    {
        using var project = new TestProject();
        var rawPath = project.WriteImage("Rock.png", 8, 4, new TestRandom(2));
        var (_, _, pixels) = Png.Read(File.ReadAllBytes(rawPath), TextureFile.MaximumSize);
        // A copy from before the image had settings, which the texture takes the place of
        var copyPath = project.Project.GetCookedPath(rawPath);
        Directory.CreateDirectory(Path.GetDirectoryName(copyPath)!);
        File.Copy(rawPath, copyPath);

        // Colors, with all of their mipmaps: 8 by 4, 4 by 2, 2 by 1 and 1 by 1
        var texture = project.Cook(rawPath, """{ "compressed": false }""");
        Assert.False(File.Exists(copyPath));
        Assert.Equal((TextureFileFormat.Rgba8Srgb, 8, 4, 4), (texture.Format, texture.Width, texture.Height, texture.LevelCount));
        var level = pixels;
        var (width, height) = (8, 4);
        for (var i = 0; i < texture.LevelCount; i++)
        {
            Assert.Equal(level, texture.GetLevel(i).ToArray());
            level = Mipmaps.Halve(level, width, height, TextureKind.Color);
            (width, height) = Mipmaps.GetNextSize(width, height);
        }

        // Cooked again, it's the same, and isn't written again
        var writeTime = File.GetLastWriteTimeUtc(project.TexturePath(rawPath));
        Assert.Null(TextureCooker.Cook(project.Project, rawPath));
        Assert.Equal(writeTime, File.GetLastWriteTimeUtc(project.TexturePath(rawPath)));

        // Other values, without mipmaps
        texture = project.Cook(rawPath, """{ "kind": "data", "compressed": false, "mipmaps": false }""");
        Assert.Equal((TextureFileFormat.Rgba8, 1), (texture.Format, texture.LevelCount));
        Assert.Equal(pixels, texture.Levels.ToArray());

        // Only the channels that the kind has: a normal map's red and green, and a gray image's red
        texture = project.Cook(rawPath, """{ "kind": "normal", "compressed": false }""");
        Assert.Equal((TextureFileFormat.Rg8, 4), (texture.Format, texture.LevelCount));
        Assert.Equal(Channels(pixels, 2), texture.GetLevel(0).ToArray());
        Assert.Equal(Channels(Mipmaps.Halve(pixels, 8, 4, TextureKind.Normal), 2), texture.GetLevel(1).ToArray());
        texture = project.Cook(rawPath, """{ "kind": "gray", "compressed": false, "mipmaps": false }""");
        Assert.Equal((TextureFileFormat.R8, 1), (texture.Format, texture.LevelCount));
        Assert.Equal(Channels(pixels, 1), texture.Levels.ToArray());

        // Without its settings, the image is copied again, and its texture deleted
        Assert.True(TextureCooker.DeleteTexture(project.Project, rawPath));
        Assert.False(File.Exists(project.TexturePath(rawPath)));
        Assert.False(TextureCooker.DeleteTexture(project.Project, rawPath));
        // Deleted, so is what it was cooked into
        project.Cook(rawPath, """{ "compressed": false }""");
        File.Copy(rawPath, copyPath);
        TextureCooker.DeleteCooked(project.Project, rawPath);
        Assert.False(File.Exists(project.TexturePath(rawPath)));
        Assert.False(File.Exists(copyPath));
    }

    [Fact]
    public void RefusesWhatItCantCook()
    {
        using var project = new TestProject();
        var rawPath = project.WriteImage("Rock.png", 8, 8, new TestRandom(3));
        project.Cook(rawPath, """{ "compressed": false }""");
        var texture = File.ReadAllBytes(project.TexturePath(rawPath));

        string[] invalidSettings =
        [
            "[]",
            """{ "kind": "normal" """,
            """{ "size": 4 }""",
            """{ "kind": "metal" }""",
            """{ "kind": 1 }""",
            """{ "compressed": "yes" }""",
            """{ "mipmaps": null }"""
        ];
        foreach (var settings in invalidSettings)
        {
            File.WriteAllText(rawPath + ".json", settings);
            Assert.False(TextureCooker.Cook(project.Project, rawPath), settings);
            // The texture from before stays, for the game to keep using
            Assert.Equal(texture, File.ReadAllBytes(project.TexturePath(rawPath)));
        }

        // An image that isn't what its name says
        File.WriteAllText(rawPath + ".json", "{}");
        File.WriteAllText(rawPath, "not a PNG image");
        Assert.False(TextureCooker.Cook(project.Project, rawPath));
        // Compressed textures are whole blocks of 4 by 4 pixels
        var oddPath = project.WriteImage("Odd.png", 6, 6, new TestRandom(4));
        File.WriteAllText(oddPath + ".json", "{}");
        Assert.False(TextureCooker.Cook(project.Project, oddPath));
        // Only PNG images are cooked
        var jpegPath = Path.Combine(project.RawFolder, "Photo.jpg");
        File.WriteAllText(jpegPath, "a JPEG image");
        File.WriteAllText(jpegPath + ".json", "{}");
        Assert.False(TextureCooker.Cook(project.Project, jpegPath));
        Assert.False(File.Exists(project.TexturePath(jpegPath)));
    }

    [Fact]
    public void CompressesImages()
    {
        Assert.SkipUnless(TestProject.HasBc7Enc, "Needs bc7enc: run ext/build-bc7enc.sh");
        using var project = new TestProject();
        var rawPath = Path.Combine(project.RawFolder, "Rock.png");
        // The most that a byte of a level can be from the mipmap it's compressed from. Each smaller level has more of the image in each
        // block, so it's compressed less well: in BC7, up to 16 in this image. A block in the wrong place, or a level that isn't there,
        // would be much further off: the image differs everywhere, and each channel differs from the others
        (string Settings, TextureKind Kind, TextureFileFormat Format, int Width, int Height, int MostError)[] cases =
        [
            ("{}", TextureKind.Color, TextureFileFormat.Bc7Srgb, 64, 32, 24),
            ("""{ "kind": "data" }""", TextureKind.Data, TextureFileFormat.Bc7, 32, 64, 24),
            ("""{ "kind": "normal" }""", TextureKind.Normal, TextureFileFormat.Bc5, 64, 64, 8),
            // Large enough that bc7enc compresses it in two strips: 256 rows, and 8
            ("""{ "kind": "gray" }""", TextureKind.Gray, TextureFileFormat.Bc4, 1024, 264, 8)
        ];
        var wrong = new List<string>();
        foreach (var (settings, kind, format, width, height, mostError) in cases)
        {
            var pixels = CreateSmoothImage(width, height);
            using (var file = File.Create(rawPath))
            {
                Png.Write(file, width, height, pixels);
            }

            var texture = project.Cook(rawPath, settings);

            Assert.Equal((format, width, height), (texture.Format, texture.Width, texture.Height));
            Assert.Equal(TextureFile.GetLevelCount(width, height), texture.LevelCount);
            var level = pixels;
            var (levelWidth, levelHeight) = (width, height);
            var channelCount = TextureFile.GetLevelLength(TextureDecoder.GetDecompressedFormat(format), 1, 1);
            for (var i = 0; i < texture.LevelCount; i++)
            {
                var decompressed = new byte[levelWidth * levelHeight * channelCount];
                TextureDecoder.Decompress(format, levelWidth, levelHeight, texture.GetLevel(i).Span, decompressed);
                var error = Channels(level, channelCount).Zip(decompressed, (expected, actual) => Math.Abs(expected - actual)).Max();
                if (error > mostError)
                {
                    wrong.Add($"{format}, level {i} of {levelWidth} by {levelHeight}: a byte is {error} from the mipmap's");
                }

                level = Mipmaps.Halve(level, levelWidth, levelHeight, kind);
                (levelWidth, levelHeight) = Mipmaps.GetNextSize(levelWidth, levelHeight);
            }
        }

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    // Each pixel's first channels
    private static byte[] Channels(byte[] pixels, int channelCount)
    {
        var channels = new byte[pixels.Length / 4 * channelCount];
        for (var i = 0; i < pixels.Length / 4; i++)
        {
            pixels.AsSpan(i * 4, channelCount).CopyTo(channels.AsSpan(i * channelCount));
        }

        return channels;
    }

    // Smooth, as most of a texture is, and opaque: each channel rises across and down, as half a wave, in its own way, from 88 to 168
    private static byte[] CreateSmoothImage(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = pixels.AsSpan(((y * width) + x) * 4, 4);
                var across = Rise(x, width);
                var down = Rise(y, height);
                pixel[0] = ToByte((28 * across) + (12 * down));
                pixel[1] = ToByte((12 * across) + (28 * down));
                pixel[2] = ToByte((20 * across) - (20 * down));
                pixel[3] = 255;
            }
        }

        return pixels;
    }

    // From -1 at the first pixel to 1 at the last
    private static double Rise(int position, int size)
    {
        return -Math.Cos(Math.PI * position / (size - 1));
    }

    private static byte ToByte(double value)
    {
        return (byte)Math.Round(128 + value);
    }

    /// <summary>
    ///     A game's assets in a temporary folder, with images in Assets/Raw/Textures.
    /// </summary>
    private sealed class TestProject : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("assetyard-tests-");

        public TestProject()
        {
            RawFolder = Path.Combine(_folder.FullName, "Assets", "Raw", "Textures");
            Directory.CreateDirectory(RawFolder);
            Project = Assert.Single(AssetProject.FindAll(_folder.FullName));
        }

        /// <summary>
        ///     Gets whether bc7enc is next to the tests, where Assetyard looks for it.
        /// </summary>
        public static bool HasBc7Enc =>
            File.Exists(Path.Combine(AppContext.BaseDirectory, "bc7enc", OperatingSystem.IsWindows() ? "bc7enc.exe" : "bc7enc"));

        public AssetProject Project { get; }

        public string RawFolder { get; }

        public string WriteImage(
            string name,
            int width,
            int height,
            TestRandom random)
        {
            var pixels = new byte[width * height * 4];
            random.NextBytes(pixels);
            var path = Path.Combine(RawFolder, name);
            using var file = File.Create(path);
            Png.Write(file, width, height, pixels);
            return path;
        }

        public string TexturePath(string rawPath)
        {
            return Path.ChangeExtension(Project.GetCookedPath(rawPath), TextureFile.Extension);
        }

        // Cooks an image with these settings, which must succeed, and reads its texture
        public TextureFile Cook(string rawPath, string settings)
        {
            File.WriteAllText(rawPath + ".json", settings);
            Assert.True(TextureCooker.Cook(Project, rawPath));
            return TextureFile.Read(File.ReadAllBytes(TexturePath(rawPath)));
        }

        public void Dispose()
        {
            _folder.Delete(recursive: true);
        }
    }
}
