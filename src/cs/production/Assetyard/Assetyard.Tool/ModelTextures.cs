// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Compresses the textures of a cooked model, a .glb file (binary glTF): each image that its materials use, for what they use it.
///     Colors, the base color and glow, are BC7 in sRGB; normal maps BC5; occlusion on its own BC4; and the rest BC7, such as metallic
///     and roughness, which glTF has in one image. A <see cref="TextureFile" /> with mipmaps takes the place of each image, with the glTF
///     extension <see cref="TextureFile.GltfExtension" />. Images that a material shows sharp, with the nearest pixel, stay as they are:
///     compression blurs pixel art.
/// </summary>
internal static class ModelTextures
{
    // glTF's numbers for filters are OpenGL's: GL_NEAREST
    private const int NearestFilter = 9728;

    private const string PngMediaType = "image/png";

    [Flags]
    private enum ImageUses
    {
        None = 0,
        Color = 1 << 0,
        Data = 1 << 1,
        Normal = 1 << 2,
        Occlusion = 1 << 3,
        Sharp = 1 << 4
    }

    /// <summary>
    ///     Compresses the textures of a model.
    /// </summary>
    /// <param name="glb">The model.</param>
    /// <param name="warnings">Where to add what could be better, each line indented by two spaces.</param>
    /// <param name="error">Why it failed, each line indented by two spaces; or null.</param>
    /// <returns>The model with its textures compressed; the same when it has none to compress; or null when it failed.</returns>
    public static byte[]? Compress(
        byte[] glb,
        List<string> warnings,
        out string? error)
    {
        error = null;
        try
        {
            var (root, binary) = Glb.Read(glb);
            return Compress(glb, root, binary, warnings, out error);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentOutOfRangeException or FormatException)
        {
            error = $"  The model that Blender wrote can't be read: {exception.Message}";
            return null;
        }
    }

    private static byte[]? Compress(
        byte[] glb,
        JsonObject root,
        byte[] binary,
        List<string> warnings,
        out string? error)
    {
        error = null;
        var images = root["images"] as JsonArray ?? [];
        var bufferViews = root["bufferViews"] as JsonArray ?? [];
        var compressible = GetUses(root)
            .Where(item => !item.Value.HasFlag(ImageUses.Sharp) && HasOwnBytes(root, images, item.Key))
            .OrderBy(item => item.Key)
            .ToList();
        if (!Glb.IsOneBuffer(root) || compressible.Count == 0)
        {
            return glb;
        }

        if (Bc7Enc.Path == null)
        {
            warnings.Add("  Its textures aren't compressed: that needs bc7enc");
            return glb;
        }

        var jobs = new List<ImageJob>();
        foreach (var (index, uses) in compressible)
        {
            var image = images[index]!;
            var name = image["name"]?.GetValue<string>() ?? $"{index}";
            if (image["mimeType"]?.GetValue<string>() != PngMediaType)
            {
                warnings.Add($"  The image {name} isn't compressed: it isn't PNG");
                continue;
            }

            var view = image["bufferView"]!.GetValue<int>();
            jobs.Add(new ImageJob(name, view, GetKind(uses), Glb.GetBytes(binary, bufferViews[view]!).ToArray()));
        }

        // The JSON was read above: it can't be read from several threads at once
        var results = new ImageResult[jobs.Count];
        Parallel.For(0, jobs.Count, i => results[i] = CompressImage(jobs[i]));
        warnings.AddRange(results.Select(result => result.Warning).OfType<string>());
        var errors = results.Select(result => result.Error).OfType<string>().ToList();
        if (errors.Count > 0)
        {
            error = string.Join(Environment.NewLine, errors);
            return null;
        }

        // By buffer view: the texture that takes the place of the image there
        var textures = jobs.Zip(results)
            .Where(item => item.Second.Texture != null)
            .ToDictionary(item => item.First.View, item => item.Second.Texture!);
        if (textures.Count == 0)
        {
            return glb;
        }

        var newBinary = MoveBufferViews(bufferViews, binary, textures);
        root["buffers"]![0]!["byteLength"] = newBinary.Length;
        UseTextures(root, images, textures.Keys.ToHashSet());
        return Glb.Write(root, newBinary);
    }

    // What each image is used for, by the materials, and whether one shows it sharp
    private static Dictionary<int, ImageUses> GetUses(JsonObject root)
    {
        var uses = new Dictionary<int, ImageUses>();
        foreach (var material in (root["materials"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var surface = material["pbrMetallicRoughness"];
            AddUse(root, uses, surface?["baseColorTexture"], ImageUses.Color);
            AddUse(root, uses, surface?["metallicRoughnessTexture"], ImageUses.Data);
            AddUse(root, uses, material["normalTexture"], ImageUses.Normal);
            AddUse(root, uses, material["occlusionTexture"], ImageUses.Occlusion);
            AddUse(root, uses, material["emissiveTexture"], ImageUses.Color);
        }

        return uses;
    }

    private static void AddUse(
        JsonObject root,
        Dictionary<int, ImageUses> uses,
        JsonNode? textureInfo,
        ImageUses use)
    {
        if (textureInfo?["index"]?.GetValue<int>() is not { } textureIndex ||
            root["textures"]?[textureIndex] is not JsonObject texture ||
            texture["source"]?.GetValue<int>() is not { } image)
        {
            return;
        }

        var sampler = texture["sampler"]?.GetValue<int>() is { } samplerIndex ? root["samplers"]?[samplerIndex] : null;
        var isSharp = sampler?["magFilter"]?.GetValue<int>() == NearestFilter;
        uses[image] = uses.GetValueOrDefault(image) | use | (isSharp ? ImageUses.Sharp : ImageUses.None);
    }

    // Whether the image's bytes are its own: in a buffer view that no other image, nor the vertices, use. glTF allows that, and Blender
    // doesn't do it
    private static bool HasOwnBytes(
        JsonObject root,
        JsonArray images,
        int imageIndex)
    {
        if (images[imageIndex]?["bufferView"]?.GetValue<int>() is not { } view)
        {
            return false;
        }

        var isOtherImage = images.Where((_, index) => index != imageIndex).Any(image => image?["bufferView"]?.GetValue<int>() == view);
        var isAccessor = (root["accessors"] as JsonArray ?? []).Any(accessor => accessor?["bufferView"]?.GetValue<int>() == view);
        return !isOtherImage && !isAccessor;
    }

    // Colors as colors, even when the image is also something else: shaders read the same blocks as colors or not, whichever they ask for
    private static TextureKind GetKind(ImageUses uses)
    {
        if (uses.HasFlag(ImageUses.Color))
        {
            return TextureKind.Color;
        }

        return uses switch
        {
            ImageUses.Normal => TextureKind.Normal,
            ImageUses.Occlusion => TextureKind.Gray,
            _ => TextureKind.Data
        };
    }

    // The image as a texture; or why not: a warning when it stays as it is, and an error when it can't be read or compressed
    private static ImageResult CompressImage(ImageJob job)
    {
        int width;
        int height;
        byte[] pixels;
        try
        {
            (width, height, pixels) = Png.Read(job.Png, TextureFile.MaximumSize);
        }
        catch (InvalidDataException exception)
        {
            return new ImageResult(Error: $"  The image {job.Name} can't be read: {exception.Message}");
        }

        if (!TextureEncoder.IsCompressible(width, height))
        {
            return new ImageResult(
                Warning: $"  The image {job.Name} isn't compressed: it's {width} by {height} pixels, and only images whose width and height " +
                         "are multiples of 4 are");
        }

        var file = TextureEncoder.Encode(job.Kind, isCompressed: true, hasMipmaps: true, width, height, pixels, out var error);
        if (file == null)
        {
            return new ImageResult(Error: $"  The image {job.Name} can't be compressed:{Environment.NewLine}{error}");
        }

        using var stream = new MemoryStream();
        file.Write(stream);
        return new ImageResult(Texture: stream.ToArray());
    }

    // The buffer views one after the other again, with the textures in place of their images. Each starts at a multiple of 4, as glTF needs
    // for vertices
    private static byte[] MoveBufferViews(
        JsonArray bufferViews,
        byte[] binary,
        Dictionary<int, byte[]> textures)
    {
        using var stream = new MemoryStream();
        for (var i = 0; i < bufferViews.Count; i++)
        {
            var view = bufferViews[i]!;
            var bytes = textures.TryGetValue(i, out var texture) ? texture : Glb.GetBytes(binary, view);
            while (stream.Length % 4 != 0)
            {
                stream.WriteByte(0);
            }

            view["byteOffset"] = (int)stream.Length;
            view["byteLength"] = bytes.Length;
            stream.Write(bytes);
        }

        return stream.ToArray();
    }

    // The images are textures, and the textures name them in the extension
    private static void UseTextures(
        JsonObject root,
        JsonArray images,
        HashSet<int> textureViews)
    {
        var textureImages = new HashSet<int>();
        for (var i = 0; i < images.Count; i++)
        {
            if (images[i]?["bufferView"]?.GetValue<int>() is { } view && textureViews.Contains(view))
            {
                images[i]!["mimeType"] = TextureFile.GltfMediaType;
                textureImages.Add(i);
            }
        }

        foreach (var texture in (root["textures"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (texture["source"]?.GetValue<int>() is not { } image || !textureImages.Contains(image))
            {
                continue;
            }

            texture.Remove("source");
            if (texture["extensions"] is not JsonObject extensions)
            {
                extensions = [];
                texture["extensions"] = extensions;
            }

            extensions[TextureFile.GltfExtension] = new JsonObject { ["source"] = image };
        }

        // Required: without it, a texture has no image
        Glb.AddExtension(root, TextureFile.GltfExtension, isRequired: true);
    }

    // An image to compress: its name for messages, its buffer view, what it holds, and its PNG file
    private sealed record ImageJob(
        string Name,
        int View,
        TextureKind Kind,
        byte[] Png);

    // The texture of an image; or a warning, when the image stays as it is; or an error, which makes the model fail
    private readonly record struct ImageResult(
        byte[]? Texture = null,
        string? Warning = null,
        string? Error = null);
}
