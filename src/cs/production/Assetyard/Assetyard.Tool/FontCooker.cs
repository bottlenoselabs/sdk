// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks fonts: <c>&lt;name&gt;.ttf</c> or <c>&lt;name&gt;.otf</c> to <c>&lt;name&gt;.font</c>, a <see cref="FontFile" /> with the
///     font and an atlas of its glyphs as multi-channel signed distance fields, drawn by msdf-atlas-gen. It has the glyphs of the
///     characters in <see cref="DefaultCharacters" />, and of those in its settings, <c>&lt;name&gt;.ttf.json</c> or
///     <c>&lt;name&gt;.otf.json</c>, if there's one.
/// </summary>
internal static class FontCooker
{
    // A font's settings are named after the whole file, extension too, as raw assets keep theirs: Title.ttf.json
    private const string SettingsExtension = ".json";

    // How many pixels of the atlas an em is, and how many pixels the distance goes from 0 to 1 over. With 16, the distance changes by
    // 16 of 255 for each pixel, as in the single-channel signed distance fields that SDL_ttf draws (TTF_SetFontSDF) for characters
    // that aren't in the atlas, so a game can draw both alike
    private const int Size = 48;
    private const int DistanceRange = 16;

    // The file msdf-atlas-gen writes with -format rgba: "RGBA", the width and the height, big-endian, then the pixels
    private const int RgbaHeaderSize = 12;

    private static readonly string[] FontExtensions = [".ttf", ".otf"];

    // Characters that fonts don't have: the last two of each plane of Unicode are never characters
    private static readonly int[] MissingCharacters = [0x10FFFF, 0x10FFFE, 0xFFFF];

    /// <summary>
    ///     Gets the characters every cooked font has, when the font has them: those of English and of most languages of Western
    ///     Europe, the printable characters of Unicode's Basic Latin and Latin-1 Supplement.
    /// </summary>
    public static IEnumerable<int> DefaultCharacters => Enumerable.Range(0x20, 0x7F - 0x20).Concat(Enumerable.Range(0xA0, 0x100 - 0xA0));

    /// <summary>
    ///     Gets whether <paramref name="path" /> is a font: a .ttf or .otf file.
    /// </summary>
    public static bool IsFont(string path)
    {
        return !AssetProject.IsHidden(path) && FontExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is the settings of a font, <c>&lt;name&gt;.ttf.json</c> or <c>&lt;name&gt;.otf.json</c>,
    ///     so it isn't cooked itself.
    /// </summary>
    public static bool IsSettings(string path)
    {
        return path.EndsWith(SettingsExtension, StringComparison.OrdinalIgnoreCase) && IsFont(path[..^SettingsExtension.Length]);
    }

    /// <summary>
    ///     Gets the font that the settings at <paramref name="settingsPath" /> are for, or null when there's none.
    /// </summary>
    public static string? GetFontOfSettings(string settingsPath)
    {
        var font = settingsPath[..^SettingsExtension.Length];
        return File.Exists(font) ? font : null;
    }

    /// <summary>
    ///     Cooks a font. Returns true when it cooked, false when it failed, after logging why and leaving the previous cooked file
    ///     as it was, and null when it cooked to the same file as before, which isn't written again, so a running game doesn't
    ///     reload it.
    /// </summary>
    public static bool? Cook(AssetProject project, string rawPath)
    {
        Log.Cooking(project, rawPath);
        var rawBase = RemoveExtension(rawPath);
        var other = FontExtensions.Select(extension => rawBase + extension)
            .FirstOrDefault(path => !path.Equals(rawPath, StringComparison.OrdinalIgnoreCase) && File.Exists(path));
        if (other != null)
        {
            Log.Failed(project, rawPath, $"  {project.Relative(other)} cooks to the same file; rename one of them");
            return false;
        }

        var tool = MsdfAtlasGen.Path;
        if (tool == null)
        {
            Log.Failed(project, rawPath, "  Cooking a font needs msdf-atlas-gen");
            return false;
        }

        var font = File.ReadAllBytes(rawPath);
        Dictionary<int, int> glyphsOfCharacters;
        List<int> characters;
        try
        {
            glyphsOfCharacters = CharacterMap.Read(font);
            characters = ReadCharacters(rawPath + SettingsExtension);
        }
        catch (InvalidDataException exception)
        {
            Log.Failed(project, rawPath, $"  {exception.Message}");
            return false;
        }

        var warnings = new List<string>();
        var missing = characters.Where(character => !glyphsOfCharacters.ContainsKey(character)).ToList();
        if (missing.Count > 0)
        {
            warnings.Add($"  The font has no glyph for {Describe(missing)}, from {project.Relative(rawPath + SettingsExtension)}");
        }

        // Glyph 0 too: it's what SDL_ttf shows for a character that the font doesn't have, so it has one of those
        var characterOfGlyph = new Dictionary<int, int> { [0] = MissingCharacters.First(character => !glyphsOfCharacters.ContainsKey(character)) };
        foreach (var character in DefaultCharacters.Concat(characters))
        {
            if (glyphsOfCharacters.TryGetValue(character, out var glyph))
            {
                characterOfGlyph.TryAdd(glyph, character);
            }
        }

        var temporaryFolder = Directory.CreateTempSubdirectory("assetyard-");
        try
        {
            var glyphSetPath = Path.Combine(temporaryFolder.FullName, "glyphs.txt");
            var imagePath = Path.Combine(temporaryFolder.FullName, "atlas.rgba");
            var jsonPath = Path.Combine(temporaryFolder.FullName, "atlas.json");
            File.WriteAllText(glyphSetPath, string.Join(", ", characterOfGlyph.Keys.Order()));
            string[] arguments =
            [
                "-font", rawPath,
                "-glyphset", glyphSetPath,
                // A signed distance field in red, green and blue, with sharp corners, and a plain one in alpha
                "-type", "mtsdf",
                "-format", "rgba",
                "-imageout", imagePath,
                "-json", jsonPath,
                "-size", Size.ToString(CultureInfo.InvariantCulture),
                "-pxrange", DistanceRange.ToString(CultureInfo.InvariantCulture),
                "-yorigin", "top",
                // A width and height that are powers of two
                "-potr"
            ];
            var (isSuccess, _, errors) = Tool.Run(tool, arguments);
            if (!isSuccess || !File.Exists(imagePath) || !File.Exists(jsonPath))
            {
                Log.Failed(project, rawPath, Indent(errors.Length > 0 ? errors : "msdf-atlas-gen stopped without an error message"));
                return false;
            }

            FontFile cooked;
            List<int> flawedGlyphs;
            try
            {
                cooked = ReadAtlas(font, characterOfGlyph, File.ReadAllBytes(imagePath), File.ReadAllBytes(jsonPath), out flawedGlyphs);
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                Log.Failed(project, rawPath, $"  msdf-atlas-gen wrote something unexpected: {exception.Message}");
                return false;
            }

            if (flawedGlyphs.Count > 0)
            {
                var flawedCharacters = flawedGlyphs.Select(glyph => characterOfGlyph[glyph]).Order().ToList();
                warnings.Add(
                    $"  Outlines overlap in {Describe(flawedCharacters)}, so their corners are rounded. A font editor can merge them, such as FontForge's Element > Overlap > Remove Overlap");
            }

            return Write(project, rawPath, cooked, warnings.Count > 0 ? string.Join(Environment.NewLine, warnings) : null);
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }
    }

    /// <summary>
    ///     Deletes a font's cooked file, after its raw file was deleted or renamed.
    /// </summary>
    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var cookedPath = CookedPath(project, rawPath);
        if (File.Exists(cookedPath))
        {
            File.Delete(cookedPath);
            Log.Deleted(project, rawPath, "file was");
        }
    }

    /// <summary>
    ///     Gets which glyphs to give the distance in alpha in all four channels, because their multi-channel distance has flaws: it
    ///     can't keep the corners where outlines overlap, without first merging them (with Skia, which msdf-atlas-gen is built
    ///     without; ext/build-msdf.sh). It finds them where a GPU would: between the pixels, where it blends them.
    /// </summary>
    internal static bool HasFlaws(
        ReadOnlySpan<byte> pixels,
        int atlasWidth,
        FontFile.Bounds atlasBounds,
        float distanceRange)
    {
        // Where they disagree by less, it's corners that the multi-channel distance keeps sharp and the plain one rounds
        var onePixel = 255f / distanceRange;
        var edge = 255f / 2;
        var (left, top, right, bottom) = PixelBounds(atlasBounds);
        ReadOnlySpan<float> steps = [0.25f, 0.5f, 0.75f];
        for (var y = top; y < bottom - 1; y++)
        {
            for (var x = left; x < right - 1; x++)
            {
                foreach (var stepY in steps)
                {
                    foreach (var stepX in steps)
                    {
                        var sharpDistance = Median(
                            Blend(pixels, atlasWidth, x, y, stepX, stepY, 0),
                            Blend(pixels, atlasWidth, x, y, stepX, stepY, 1),
                            Blend(pixels, atlasWidth, x, y, stepX, stepY, 2));
                        var plainDistance = Blend(pixels, atlasWidth, x, y, stepX, stepY, 3);
                        var isInsideSharp = sharpDistance >= edge;
                        var isInsidePlain = plainDistance >= edge;
                        if (isInsideSharp != isInsidePlain && MathF.Abs(plainDistance - edge) > onePixel)
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static FontFile ReadAtlas(
        byte[] font,
        Dictionary<int, int> characterOfGlyph,
        byte[] image,
        byte[] json,
        out List<int> flawedGlyphs)
    {
        if (image.Length < RgbaHeaderSize || !image.AsSpan(0, 4).SequenceEqual("RGBA"u8))
        {
            throw new InvalidDataException("msdf-atlas-gen wrote an image in another format.");
        }

        var width = (int)BinaryPrimitives.ReadUInt32BigEndian(image.AsSpan(4));
        var height = (int)BinaryPrimitives.ReadUInt32BigEndian(image.AsSpan(8));
        var pixels = image.AsSpan(RgbaHeaderSize).ToArray();
        using var document = JsonDocument.Parse(json);
        var atlas = document.RootElement.GetProperty("atlas");
        var distanceRange = atlas.GetProperty("distanceRange").GetSingle();
        var glyphs = new List<FontFile.Glyph>();
        flawedGlyphs = [];
        foreach (var element in document.RootElement.GetProperty("glyphs").EnumerateArray())
        {
            var index = element.GetProperty("index").GetInt32();
            var glyph = new FontFile.Glyph(
                index,
                characterOfGlyph[index],
                ReadBounds(element, "planeBounds"),
                ReadBounds(element, "atlasBounds"));
            if (!glyph.AtlasBounds.IsEmpty && HasFlaws(pixels, width, glyph.AtlasBounds, distanceRange))
            {
                UsePlainDistance(pixels, width, glyph.AtlasBounds);
                flawedGlyphs.Add(glyph.Index);
            }

            glyphs.Add(glyph);
        }

        return new FontFile(distanceRange, atlas.GetProperty("size").GetSingle(), width, height, glyphs, font, pixels);
    }

    // Glyphs with nothing to draw, such as a space, have no bounds
    private static FontFile.Bounds ReadBounds(JsonElement glyph, string name)
    {
        if (!glyph.TryGetProperty(name, out var bounds))
        {
            return default;
        }

        return new FontFile.Bounds(
            bounds.GetProperty("left").GetSingle(),
            bounds.GetProperty("top").GetSingle(),
            bounds.GetProperty("right").GetSingle(),
            bounds.GetProperty("bottom").GetSingle());
    }

    private static void UsePlainDistance(
        Span<byte> pixels,
        int atlasWidth,
        FontFile.Bounds atlasBounds)
    {
        var (left, top, right, bottom) = PixelBounds(atlasBounds);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var pixel = pixels.Slice(((y * atlasWidth) + x) * 4, 4);
                pixel[..3].Fill(pixel[3]);
            }
        }
    }

    // The pixels a glyph has in the atlas. Its bounds are half a pixel inside them, on the middle of the outer pixels
    private static (int Left, int Top, int Right, int Bottom) PixelBounds(FontFile.Bounds atlasBounds)
    {
        return ((int)MathF.Floor(atlasBounds.Left), (int)MathF.Floor(atlasBounds.Top), (int)MathF.Ceiling(atlasBounds.Right), (int)MathF.Ceiling(atlasBounds.Bottom));
    }

    // A channel between four pixels, as a GPU's linear filter blends it
    private static float Blend(
        ReadOnlySpan<byte> pixels,
        int atlasWidth,
        int x,
        int y,
        float stepX,
        float stepY,
        int channel)
    {
        var upperLeft = pixels[(((y * atlasWidth) + x) * 4) + channel];
        var upperRight = pixels[(((y * atlasWidth) + x + 1) * 4) + channel];
        var lowerLeft = pixels[((((y + 1) * atlasWidth) + x) * 4) + channel];
        var lowerRight = pixels[((((y + 1) * atlasWidth) + x + 1) * 4) + channel];
        var upper = float.Lerp(upperLeft, upperRight, stepX);
        var lower = float.Lerp(lowerLeft, lowerRight, stepX);
        return float.Lerp(upper, lower, stepY);
    }

    private static float Median(
        float a,
        float b,
        float c)
    {
        return MathF.Max(MathF.Min(a, b), MathF.Min(MathF.Max(a, b), c));
    }

    // The characters in the settings, as Unicode code points: {"characters": "ĀāĂă"}. None, without settings
    private static List<int> ReadCharacters(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return [];
        }

        var settingsName = Path.GetFileName(settingsPath);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(settingsPath));
            var characters = new List<int>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name != "characters" || property.Value.ValueKind != JsonValueKind.String)
                {
                    throw new InvalidDataException($"{settingsName}: only \"characters\", with a string of the characters to add, can be in it; not \"{property.Name}\".");
                }

                // Not line breaks and tabs, which have no glyphs
                characters.AddRange(property.Value.GetString()!.EnumerateRunes().Where(rune => !Rune.IsControl(rune)).Select(rune => rune.Value));
            }

            return characters.Distinct().ToList();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{settingsName}: {exception.Message}", exception);
        }
    }

    private static bool? Write(
        AssetProject project,
        string rawPath,
        FontFile font,
        string? warnings)
    {
        var cookedPath = CookedPath(project, rawPath);
        using var stream = new MemoryStream();
        font.Write(stream);
        var bytes = stream.ToArray();
        if (File.Exists(cookedPath) && File.ReadAllBytes(cookedPath).AsSpan().SequenceEqual(bytes))
        {
            // Said anyway: after an error, it's how the user knows the font cooks again
            Log.Unchanged(project, rawPath);
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
        var temporaryPath = cookedPath + Cooker.TemporaryExtension;
        File.WriteAllBytes(temporaryPath, bytes);
        File.Move(temporaryPath, cookedPath, overwrite: true);
        Log.Cooked(project, rawPath, project.Relative(cookedPath), warnings);
        return true;
    }

    // Characters for messages, as they are and as code points: A (U+0041), Ā (U+0100)
    private static string Describe(IEnumerable<int> characters)
    {
        return string.Join(", ", characters.Select(character =>
        {
            return character == 0 ? "the glyph for characters it doesn't have" : $"{char.ConvertFromUtf32(character)} (U+{character:X4})";
        }));
    }

    private static string CookedPath(AssetProject project, string rawPath)
    {
        return RemoveExtension(project.GetCookedPath(rawPath)) + FontFile.Extension;
    }

    private static string RemoveExtension(string path)
    {
        return path[..^Path.GetExtension(path).Length];
    }

    private static string Indent(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => !string.IsNullOrWhiteSpace(line));
        return string.Join(Environment.NewLine, lines.Select(line => "  " + line));
    }
}
