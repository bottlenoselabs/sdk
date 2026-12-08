// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks images into textures, <c>&lt;name&gt;.png</c> to <c>&lt;name&gt;.texture</c>, a <see cref="TextureFile" />: those with
///     settings, <c>&lt;name&gt;.png.json</c>, which say what the image holds, whether to compress it, and whether to make mipmaps. An
///     image without settings is copied as it is, for the game to load as an image, such as a cursor.
/// </summary>
internal static class TextureCooker
{
    // An image's settings are named after the whole file, extension too, as raw assets keep theirs: Rock.png.json
    private const string SettingsExtension = ".json";

    private const string PngExtension = ".png";

    // Images that settings can be for. Only PNG ones are cooked; settings for the others fail with an error that says so
    private static readonly string[] ImageExtensions =
        [PngExtension, ".jpg", ".jpeg", ".tga", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".psd", ".exr", ".hdr"];

    /// <summary>
    ///     Gets whether <paramref name="path" /> is the settings of an image, such as <c>&lt;name&gt;.png.json</c>, so it isn't cooked itself.
    /// </summary>
    public static bool IsSettings(string path)
    {
        return path.EndsWith(SettingsExtension, StringComparison.OrdinalIgnoreCase) && IsImage(path[..^SettingsExtension.Length]);
    }

    /// <summary>
    ///     Gets the image that the settings at <paramref name="settingsPath" /> are for, or null when there's none.
    /// </summary>
    public static string? GetImageOfSettings(string settingsPath)
    {
        var image = settingsPath[..^SettingsExtension.Length];
        return File.Exists(image) ? image : null;
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is an image with settings, which is cooked into a texture.
    /// </summary>
    public static bool HasSettings(string path)
    {
        return IsImage(path) && File.Exists(path + SettingsExtension);
    }

    /// <summary>
    ///     Cooks an image with settings. Returns true when it cooked, false when it failed, after logging why and leaving the previous
    ///     cooked file as it was, and null when it cooked to the same file as before, which isn't written again, so a running game doesn't
    ///     reload it.
    /// </summary>
    public static bool? Cook(AssetProject project, string rawPath)
    {
        Log.Cooking(project, rawPath);
        var settingsPath = rawPath + SettingsExtension;
        var settingsName = Path.GetFileName(settingsPath);
        if (!rawPath.EndsWith(PngExtension, StringComparison.OrdinalIgnoreCase))
        {
            Log.Failed(
                project,
                rawPath,
                $"  Only PNG images are cooked into textures: save it as PNG, or delete {settingsName} to copy it as it is");
            return false;
        }

        Settings settings;
        int width;
        int height;
        byte[] pixels;
        try
        {
            settings = ReadSettings(settingsPath);
            (width, height, pixels) = Png.Read(File.ReadAllBytes(rawPath), TextureFile.MaximumSize);
        }
        catch (InvalidDataException exception)
        {
            Log.Failed(project, rawPath, $"  {exception.Message}");
            return false;
        }

        if (settings.IsCompressed && !TextureEncoder.IsCompressible(width, height))
        {
            Log.Failed(
                project,
                rawPath,
                $"  It's {width} by {height} pixels, and only images whose width and height are multiples of 4 are compressed. Resize it, or add \"compressed\": false to {settingsName}");
            return false;
        }

        var texture = TextureEncoder.Encode(settings.Kind, settings.IsCompressed, settings.HasMipmaps, width, height, pixels, out var error);
        if (texture == null)
        {
            Log.Failed(project, rawPath, error!);
            return false;
        }

        return Write(project, rawPath, texture);
    }

    /// <summary>
    ///     Deletes what an image was cooked into, after it was deleted or renamed: its texture, or its copy.
    /// </summary>
    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var copyPath = project.GetCookedPath(rawPath);
        if (File.Exists(copyPath))
        {
            File.Delete(copyPath);
            Log.Deleted(project, rawPath, "file was");
        }

        if (DeleteTexture(project, rawPath))
        {
            Log.Deleted(project, rawPath, "texture was");
        }
    }

    /// <summary>
    ///     Deletes the texture that a PNG image was cooked into, after its settings were deleted: it's copied as it is now. Returns whether
    ///     there was one.
    /// </summary>
    public static bool DeleteTexture(AssetProject project, string rawPath)
    {
        // Only PNG images are cooked, so the texture of an image of another format with the same name is that PNG image's
        var texturePath = CookedPath(project, rawPath);
        if (!rawPath.EndsWith(PngExtension, StringComparison.OrdinalIgnoreCase) || !File.Exists(texturePath))
        {
            return false;
        }

        File.Delete(texturePath);
        return true;
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is an image, which can have settings.
    /// </summary>
    public static bool IsImage(string path)
    {
        return !AssetProject.IsHidden(path) && ImageExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    // {"kind": "normal", "compressed": true, "mipmaps": true}, each optional: an empty object is a compressed color image with mipmaps
    private static Settings ReadSettings(string settingsPath)
    {
        var settingsName = Path.GetFileName(settingsPath);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(settingsPath));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"{settingsName}: the settings are an object, such as {{ \"kind\": \"normal\" }}.");
            }

            var settings = new Settings(TextureKind.Color, IsCompressed: true, HasMipmaps: true);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                settings = property.Name switch
                {
                    "kind" => settings with { Kind = ReadKind(settingsName, property.Value) },
                    "compressed" => settings with { IsCompressed = ReadBoolean(settingsName, property) },
                    "mipmaps" => settings with { HasMipmaps = ReadBoolean(settingsName, property) },
                    _ => throw new InvalidDataException(
                        $"{settingsName}: only \"kind\", \"compressed\" and \"mipmaps\" can be in it; not \"{property.Name}\".")
                };
            }

            return settings;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{settingsName}: {exception.Message}", exception);
        }
        catch (IOException exception)
        {
            throw new InvalidDataException($"{settingsName}: {exception.Message}", exception);
        }
    }

    private static TextureKind ReadKind(string settingsName, JsonElement value)
    {
        return value.ValueKind == JsonValueKind.String ? value.GetString() switch
        {
            "color" => TextureKind.Color,
            "data" => TextureKind.Data,
            "normal" => TextureKind.Normal,
            "gray" => TextureKind.Gray,
            _ => throw InvalidKind(settingsName)
        } : throw InvalidKind(settingsName);
    }

    private static InvalidDataException InvalidKind(string settingsName)
    {
        return new InvalidDataException(
            $"{settingsName}: \"kind\" is \"color\" (colors and opacity), \"data\" (values that aren't colors, such as roughness and metallic), \"normal\" (a normal map) or \"gray\" (one value, in red).");
    }

    private static bool ReadBoolean(string settingsName, JsonProperty property)
    {
        return property.Value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new InvalidDataException($"{settingsName}: \"{property.Name}\" is true or false.")
        };
    }

    private static bool? Write(
        AssetProject project,
        string rawPath,
        TextureFile texture)
    {
        // The image was copied as it is before it had settings
        var copyPath = project.GetCookedPath(rawPath);
        if (File.Exists(copyPath))
        {
            File.Delete(copyPath);
        }

        var cookedPath = CookedPath(project, rawPath);
        using var stream = new MemoryStream();
        texture.Write(stream);
        var bytes = stream.ToArray();
        if (File.Exists(cookedPath) && File.ReadAllBytes(cookedPath).AsSpan().SequenceEqual(bytes))
        {
            // Said anyway: after an error, it's how the user knows the texture cooks again
            Log.Unchanged(project, rawPath);
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
        var temporaryPath = cookedPath + Cooker.TemporaryExtension;
        File.WriteAllBytes(temporaryPath, bytes);
        File.Move(temporaryPath, cookedPath, overwrite: true);
        Log.Cooked(project, rawPath, project.Relative(cookedPath));
        return true;
    }

    private static string CookedPath(AssetProject project, string rawPath)
    {
        var cookedPath = project.GetCookedPath(rawPath);
        return cookedPath[..^Path.GetExtension(cookedPath).Length] + TextureFile.Extension;
    }

    // What an image's settings say, or the defaults for what they leave out
    private readonly record struct Settings(
        TextureKind Kind,
        bool IsCompressed,
        bool HasMipmaps);
}
