// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.Assetyard;

internal static class FontCooker
{
    private const string SettingsExtension = ".json";

    private const int Size = 48;
    private const int DistanceRange = 16;

    private const int RgbaHeaderSize = 12;

    private static readonly string[] FontExtensions = [".ttf", ".otf"];

    private static readonly int[] MissingCharacters = [0x10FFFF, 0x10FFFE, 0xFFFF];

    private const int MostGlyphsDescribed = 10;

    public static IEnumerable<int> DefaultCharacters => Enumerable.Range(0x20, 0x7F - 0x20).Concat(Enumerable.Range(0xA0, 0x100 - 0xA0));

    public static bool IsFont(string path)
    {
        return !AssetProject.IsHidden(path) && FontExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsSettings(string path)
    {
        return path.EndsWith(SettingsExtension, StringComparison.OrdinalIgnoreCase) && IsFont(path[..^SettingsExtension.Length]);
    }

    public static bool UsesTexts(string fontPath, IReadOnlyCollection<string> languages)
    {
        try
        {
            var texts = ReadSettings(fontPath + SettingsExtension).Texts;
            return texts == null || texts.Intersect(languages, StringComparer.OrdinalIgnoreCase).Any();
        }
        catch (InvalidDataException)
        {
            return true;
        }
    }

    public static string? GetFontOfSettings(string settingsPath)
    {
        var font = settingsPath[..^SettingsExtension.Length];
        return File.Exists(font) ? font : null;
    }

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
        Dictionary<int, SortedSet<string>> textCharacters;
        try
        {
            glyphsOfCharacters = CharacterMap.Read(font);
            var settings = ReadSettings(rawPath + SettingsExtension);
            characters = settings.Characters;
            textCharacters = TextsCooker.ReadCharacters(project, settings.Texts);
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

        var missingInTexts = textCharacters
            .Where(x => !glyphsOfCharacters.ContainsKey(x.Key) && !Rune.IsControl(new Rune(x.Key)))
            .OrderBy(x => x.Key)
            .ToList();
        if (missingInTexts.Count > 0)
        {
            var described = Describe(missingInTexts.Take(MostGlyphsDescribed).Select(x => x.Key));
            var more = missingInTexts.Count > MostGlyphsDescribed ? $" and {missingInTexts.Count - MostGlyphsDescribed} more" : string.Empty;
            var languages = string.Join(", ", missingInTexts.SelectMany(x => x.Value).Distinct().Order(StringComparer.Ordinal));
            warnings.Add(
                $"  The font has no glyph for {described}{more}, which texts in {languages} use. To show those texts in another font, leave them out of this one in {project.Relative(rawPath + SettingsExtension)}, such as with \"texts\": [\"en\"]");
        }

        var characterOfGlyph = new Dictionary<int, int> { [0] = MissingCharacters.First(character => !glyphsOfCharacters.ContainsKey(character)) };
        foreach (var character in DefaultCharacters.Concat(characters).Concat(textCharacters.Keys))
        {
            if (glyphsOfCharacters.TryGetValue(character, out var glyph))
            {
                characterOfGlyph.TryAdd(glyph, character);
            }
        }

        var bitmapOffsets = AddSubstitutes(font, glyphsOfCharacters, characterOfGlyph, warnings);
        var letterHeights = LetterHeights.Read(font, glyphsOfCharacters);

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
                "-type", "mtsdf",
                "-format", "rgba",
                "-imageout", imagePath,
                "-json", jsonPath,
                "-size", Size.ToString(CultureInfo.InvariantCulture),
                "-pxrange", DistanceRange.ToString(CultureInfo.InvariantCulture),
                "-yorigin", "top",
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
                var atlas = new Atlas(File.ReadAllBytes(imagePath), File.ReadAllBytes(jsonPath));
                cooked = ReadAtlas(font, glyphsOfCharacters, characterOfGlyph, bitmapOffsets, letterHeights, atlas, out flawedGlyphs);
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                Log.Failed(project, rawPath, $"  msdf-atlas-gen wrote something unexpected: {exception.Message}");
                return false;
            }

            if (flawedGlyphs.Count > 0)
            {
                warnings.Add(
                    $"  Outlines overlap in {DescribeGlyphs(flawedGlyphs, characterOfGlyph)}, so their corners are rounded. A font editor can merge them, such as FontForge's Element > Overlap > Remove Overlap");
            }

            return Write(project, rawPath, cooked, warnings.Count > 0 ? string.Join(Environment.NewLine, warnings) : null);
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }
    }

    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var cookedPath = CookedPath(project, rawPath);
        if (File.Exists(cookedPath))
        {
            File.Delete(cookedPath);
            Log.Deleted(project, rawPath, "file was");
        }
    }

    internal static bool HasFlaws(
        ReadOnlySpan<byte> pixels,
        int atlasWidth,
        FontFile.Bounds atlasBounds,
        float distanceRange)
    {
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

    internal static List<FontFile.CharacterRange> ToRanges(IEnumerable<int> characters)
    {
        var ranges = new List<FontFile.CharacterRange>();
        foreach (var character in characters.Order())
        {
            if (ranges.Count > 0 && ranges[^1].Last + 1 >= character)
            {
                ranges[^1] = ranges[^1] with { Last = Math.Max(ranges[^1].Last, character) };
            }
            else
            {
                ranges.Add(new FontFile.CharacterRange(character, character));
            }
        }

        return ranges;
    }

    private static Dictionary<int, FontFile.BitmapOffset> AddSubstitutes(
        byte[] font,
        Dictionary<int, int> glyphsOfCharacters,
        Dictionary<int, int> characterOfGlyph,
        List<string> warnings)
    {
        HashSet<int> closedGlyphs;
        try
        {
            closedGlyphs = GlyphSubstitutions.Close(font, characterOfGlyph.Keys);
        }
        catch (InvalidDataException exception)
        {
            warnings.Add($"  {exception.Message} Texts draw the font's box for missing characters where it puts a glyph in place of others, such as for ligatures");
            return [];
        }

        var lowestCharacterOfGlyph = new Dictionary<int, int>();
        foreach (var (character, glyph) in glyphsOfCharacters)
        {
            if (!lowestCharacterOfGlyph.TryGetValue(glyph, out var lowest) || character < lowest)
            {
                lowestCharacterOfGlyph[glyph] = character;
            }
        }

        var substitutes = closedGlyphs.Where(glyph => !characterOfGlyph.ContainsKey(glyph)).Order().ToList();
        var bitmapOffsets = GlyphOffsets.Read(font, substitutes.Where(glyph => !lowestCharacterOfGlyph.ContainsKey(glyph)));
        var unreadGlyphs = new List<int>();
        foreach (var glyph in substitutes)
        {
            if (lowestCharacterOfGlyph.TryGetValue(glyph, out var character))
            {
                characterOfGlyph[glyph] = character;
            }
            else if (bitmapOffsets.ContainsKey(glyph))
            {
                characterOfGlyph[glyph] = FontFile.NoCharacter;
            }
            else
            {
                unreadGlyphs.Add(glyph);
            }
        }

        if (unreadGlyphs.Count > 0)
        {
            warnings.Add(
                $"  Assetyard can't read the outlines of {DescribeGlyphs(unreadGlyphs, characterOfGlyph)}, which the font puts in place of others, such as for ligatures, so texts draw the font's box for missing characters there");
        }

        return bitmapOffsets;
    }

    private static FontFile ReadAtlas(
        byte[] font,
        Dictionary<int, int> glyphsOfCharacters,
        Dictionary<int, int> characterOfGlyph,
        Dictionary<int, FontFile.BitmapOffset> bitmapOffsets,
        LetterHeights letterHeights,
        Atlas atlasFiles,
        out List<int> flawedGlyphs)
    {
        var (image, json) = atlasFiles;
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
            var character = characterOfGlyph[index];
            var glyph = new FontFile.Glyph(
                index,
                character,
                character == FontFile.NoCharacter ? bitmapOffsets[index] : default,
                ReadBounds(element, "planeBounds"),
                ReadBounds(element, "atlasBounds"));
            if (!glyph.AtlasBounds.IsEmpty && HasFlaws(pixels, width, glyph.AtlasBounds, distanceRange))
            {
                UsePlainDistance(pixels, width, glyph.AtlasBounds);
                flawedGlyphs.Add(glyph.Index);
            }

            glyphs.Add(glyph);
        }

        var cookedGlyphs = glyphs.Select(glyph => glyph.Index).Where(index => index != 0).ToHashSet();
        var characters = ToRanges(glyphsOfCharacters.Where(pair => cookedGlyphs.Contains(pair.Value)).Select(pair => pair.Key));
        return new FontFile(
            distanceRange,
            atlas.GetProperty("size").GetSingle(),
            letterHeights.CapHeight,
            letterHeights.XHeight,
            width,
            height,
            glyphs,
            characters,
            font,
            pixels);
    }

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

    private static (int Left, int Top, int Right, int Bottom) PixelBounds(FontFile.Bounds atlasBounds)
    {
        return ((int)MathF.Floor(atlasBounds.Left), (int)MathF.Floor(atlasBounds.Top), (int)MathF.Ceiling(atlasBounds.Right), (int)MathF.Ceiling(atlasBounds.Bottom));
    }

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

    private static FontSettings ReadSettings(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return new FontSettings([], null);
        }

        var settingsName = Path.GetFileName(settingsPath);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(settingsPath));
            var characters = new List<int>();
            string[]? texts = null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name == "characters" && property.Value.ValueKind == JsonValueKind.String)
                {
                    characters.AddRange(property.Value.GetString()!.EnumerateRunes().Where(rune => !Rune.IsControl(rune)).Select(rune => rune.Value));
                }
                else if (property.Name == "texts" && property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    texts = property.Value.GetBoolean() ? null : [];
                }
                else if (property.Name == "texts" &&
                    property.Value.ValueKind == JsonValueKind.Array &&
                    property.Value.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String))
                {
                    texts = [.. property.Value.EnumerateArray().Select(x => x.GetString()!)];
                }
                else
                {
                    throw new InvalidDataException(
                        $"{settingsName}: it can have \"characters\", with a string of the characters to add, and \"texts\", with true, false, or the languages of the texts to add the characters of; not \"{property.Name}\" with that.");
                }
            }

            return new FontSettings([.. characters.Distinct()], texts);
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

    private static string Describe(IEnumerable<int> characters)
    {
        return string.Join(", ", characters.Select(DescribeCharacter));
    }

    private static string DescribeGlyphs(List<int> glyphs, Dictionary<int, int> characterOfGlyph)
    {
        var descriptions = glyphs.Order().Select(glyph =>
        {
            return glyph == 0 ? "the glyph for characters it doesn't have"
                : characterOfGlyph.TryGetValue(glyph, out var character) && character != FontFile.NoCharacter ? DescribeCharacter(character)
                : $"glyph {glyph}";
        }).ToList();
        var described = string.Join(", ", descriptions.Take(MostGlyphsDescribed));
        return descriptions.Count > MostGlyphsDescribed ? $"{described} and {descriptions.Count - MostGlyphsDescribed} more" : described;
    }

    private static string DescribeCharacter(int character)
    {
        return $"{char.ConvertFromUtf32(character)} (U+{character:X4})";
    }

    private static string CookedPath(AssetProject project, string rawPath)
    {
        return RemoveExtension(project.GetCookedPath(rawPath)) + FontFile.Extension;
    }

    private static string RemoveExtension(string path)
    {
        return path[..^Path.GetExtension(path).Length];
    }

    private sealed record FontSettings(List<int> Characters, string[]? Texts);

    private readonly record struct Atlas(
        byte[] Image,
        byte[] Json);

    private static string Indent(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => !string.IsNullOrWhiteSpace(line));
        return string.Join(Environment.NewLine, lines.Select(line => "  " + line));
    }
}
