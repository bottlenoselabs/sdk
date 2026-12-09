// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

internal static class TextureCooker
{
    private const string SettingsExtension = ".json";

    private const string PngExtension = ".png";

    private static readonly string[] ImageExtensions =
        [PngExtension, ".jpg", ".jpeg", ".tga", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".psd", ".exr", ".hdr"];

    public static bool IsSettings(string path)
    {
        return path.EndsWith(SettingsExtension, StringComparison.OrdinalIgnoreCase) && IsImage(path[..^SettingsExtension.Length]);
    }

    public static string? GetImageOfSettings(string settingsPath)
    {
        var image = settingsPath[..^SettingsExtension.Length];
        return File.Exists(image) ? image : null;
    }

    public static bool HasSettings(string path)
    {
        return IsImage(path) && File.Exists(path + SettingsExtension);
    }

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

    public static bool DeleteTexture(AssetProject project, string rawPath)
    {
        var texturePath = CookedPath(project, rawPath);
        if (!rawPath.EndsWith(PngExtension, StringComparison.OrdinalIgnoreCase) || !File.Exists(texturePath))
        {
            return false;
        }

        File.Delete(texturePath);
        return true;
    }

    public static bool IsImage(string path)
    {
        return !AssetProject.IsHidden(path) && ImageExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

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

    private readonly record struct Settings(
        TextureKind Kind,
        bool IsCompressed,
        bool HasMipmaps);
}
