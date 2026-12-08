// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Compressing the textures of cooked models: which images are compressed, to what, and the .glb file around them. The models are
///     made here. Compressing needs bc7enc next to the tests (ext/build-bc7enc.sh), and is skipped without it.
/// </summary>
public sealed class ModelTexturesTests
{
    private const uint Magic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinaryChunkType = 0x004E4942;

    private static bool HasBc7Enc =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "bc7enc", OperatingSystem.IsWindows() ? "bc7enc.exe" : "bc7enc"));

    [Fact]
    public void CompressesEachImageForWhatMaterialsUseItFor()
    {
        Assert.SkipUnless(HasBc7Enc, "Needs bc7enc: run ext/build-bc7enc.sh");
        var model = new TestModel();
        var color = model.AddImage("Color", 8, 8);
        var normal = model.AddImage("Normal", 8, 8);
        var vertexView = model.AddView([.. Enumerable.Range(0, 36).Select(value => (byte)value)]);
        var occlusion = model.AddImage("Occlusion", 8, 4);
        // Occlusion, roughness and metallic in one image, as glTF has them
        var occlusionRoughnessMetallic = model.AddImage("OcclusionRoughnessMetallic", 4, 4);
        var glow = model.AddImage("Glow", 4, 8);
        // Shown sharp by one material, and smooth by another
        var pixelArt = model.AddImage("PixelArt", 8, 8);
        var odd = model.AddImage("Odd", 6, 6);
        var photo = model.AddImage("Photo", "image/jpeg", "not really a JPEG image"u8.ToArray());
        var unused = model.AddImage("Unused", 8, 8);
        var root = model.CreateJson(
            """
            {
              "asset": { "version": "2.0" },
              "extensionsUsed": ["KHR_materials_emissive_strength"],
              "accessors": [{ "bufferView": 2, "componentType": 5126, "count": 3, "type": "VEC3" }],
              "samplers": [{ "magFilter": 9728, "minFilter": 9728 }, { "magFilter": 9729 }],
              "textures": [
                { "source": 0 }, { "source": 1, "extensions": { "EXAMPLE_other": {} } }, { "source": 2 }, { "source": 3 }, { "source": 4 },
                { "source": 5, "sampler": 0 }, { "source": 6 }, { "source": 7 }, { "source": 8 }, { "source": 5, "sampler": 1 }
              ],
              "materials": [
                {
                  "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 }, "metallicRoughnessTexture": { "index": 3 } },
                  "normalTexture": { "index": 1 }, "occlusionTexture": { "index": 3 }, "emissiveTexture": { "index": 4 }
                },
                { "pbrMetallicRoughness": { "baseColorTexture": { "index": 5 } }, "occlusionTexture": { "index": 2 } },
                { "pbrMetallicRoughness": { "baseColorTexture": { "index": 7 } }, "normalTexture": { "index": 6 }, "emissiveTexture": { "index": 9 } }
              ]
            }
            """);
        var warnings = new List<string>();

        var glb = ModelTextures.Compress(model.CreateGlb(root), warnings, out var error);

        Assert.Null(error);
        Assert.NotNull(glb);
        var (result, binary) = ReadGlb(glb);
        var images = result["images"]!.AsArray();
        var textures = result["textures"]!.AsArray();
        var views = result["bufferViews"]!.AsArray();
        (int Image, TextureFileFormat Format, int Width, int Height)[] compressed =
        [
            (color, TextureFileFormat.Bc7Srgb, 8, 8),
            (normal, TextureFileFormat.Bc5, 8, 8),
            (occlusion, TextureFileFormat.Bc4, 8, 4),
            (occlusionRoughnessMetallic, TextureFileFormat.Bc7, 4, 4),
            (glow, TextureFileFormat.Bc7Srgb, 4, 8)
        ];
        foreach (var (image, format, width, height) in compressed)
        {
            var name = images[image]!["name"]!.GetValue<string>();
            Assert.Equal(TextureFile.GltfMediaType, images[image]!["mimeType"]!.GetValue<string>());
            var texture = TextureFile.Read(GetView(binary, views, images[image]!["bufferView"]!.GetValue<int>()));
            Assert.True(
                (format, width, height, TextureFile.GetLevelCount(width, height)) == (texture.Format, texture.Width, texture.Height, texture.LevelCount),
                $"{name} is {texture.Format}, {texture.Width} by {texture.Height}, with {texture.LevelCount} levels");
            // Its texture names it in the extension, and not as its source: programs without the extension can't read it
            Assert.Null(textures[image]!["source"]);
            Assert.Equal(image, textures[image]!["extensions"]![TextureFile.GltfExtension]!["source"]!.GetValue<int>());
        }

        Assert.NotNull(textures[normal]!["extensions"]!["EXAMPLE_other"]);
        int[] unchanged = [pixelArt, odd, photo, unused];
        foreach (var image in unchanged)
        {
            Assert.Equal(model.Views[model.ImageViews[image]], GetView(binary, views, images[image]!["bufferView"]!.GetValue<int>()));
            Assert.Equal(image, textures[image]!["source"]!.GetValue<int>());
            Assert.Null(textures[image]!["extensions"]);
        }

        Assert.Equal(pixelArt, textures[9]!["source"]!.GetValue<int>());
        Assert.Equal("image/png", images[pixelArt]!["mimeType"]!.GetValue<string>());
        Assert.Equal("image/jpeg", images[photo]!["mimeType"]!.GetValue<string>());
        Assert.Equal(model.Views[vertexView], GetView(binary, views, vertexView));
        string[] used = ["KHR_materials_emissive_strength", TextureFile.GltfExtension];
        string[] required = [TextureFile.GltfExtension];
        Assert.Equal(used, result["extensionsUsed"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.Equal(required, result["extensionsRequired"]!.AsArray().Select(item => item!.GetValue<string>()));
        string[] expectedWarnings =
        [
            "  The image Photo isn't compressed: it isn't PNG",
            "  The image Odd isn't compressed: it's 6 by 6 pixels, and only images whose width and height are multiples of 4 are"
        ];
        Assert.Equal(expectedWarnings, warnings);

        // The buffer views follow each other in the buffer, each from a multiple of 4, as vertices need
        var end = 0;
        foreach (var view in views)
        {
            var offset = view!["byteOffset"]!.GetValue<int>();
            Assert.True(offset % 4 == 0 && offset >= end && offset < end + 4, $"A buffer view starts at {offset}, after one that ends at {end}");
            end = offset + view["byteLength"]!.GetValue<int>();
        }

        Assert.Equal(end, result["buffers"]![0]!["byteLength"]!.GetValue<int>());
    }

    [Fact]
    public void ModelsWithoutTexturesToCompressStayTheSame()
    {
        // No images, and no binary chunk
        var model = new TestModel();
        var glb = model.CreateGlb(model.CreateJson("""{ "asset": { "version": "2.0" } }"""));
        Assert.Same(glb, ModelTextures.Compress(glb, [], out var error));
        Assert.Null(error);

        // Images that are only shown sharp, or not at all
        model = new TestModel();
        model.AddImage("PixelArt", 8, 8);
        model.AddImage("Unused", 8, 8);
        var root = model.CreateJson(
            """
            {
              "asset": { "version": "2.0" },
              "samplers": [{ "magFilter": 9728 }],
              "textures": [{ "source": 0, "sampler": 0 }],
              "materials": [{ "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } }]
            }
            """);
        glb = model.CreateGlb(root);
        var warnings = new List<string>();
        Assert.Same(glb, ModelTextures.Compress(glb, warnings, out error));
        Assert.Empty(warnings);

        // Images in another file, which only a .gltf file has
        root = model.CreateJson("""{ "textures": [{ "source": 0 }], "materials": [{ "normalTexture": { "index": 0 } }] }""");
        root["buffers"]![0]!["uri"] = "Model.bin";
        glb = model.CreateGlb(root);
        Assert.Same(glb, ModelTextures.Compress(glb, warnings, out error));
        Assert.Empty(warnings);
    }

    [Fact]
    public void RefusesWhatIsntAModel()
    {
        Assert.Null(ModelTextures.Compress("not a model"u8.ToArray(), [], out var error));
        Assert.Equal("  The model that Blender wrote can't be read: it isn't binary glTF 2.0", error);

        var model = new TestModel();
        Assert.Null(ModelTextures.Compress(model.CreateGlb("[]"u8.ToArray()), [], out error));
        Assert.Equal("  The model that Blender wrote can't be read: its JSON isn't an object", error);
        Assert.Null(ModelTextures.Compress(model.CreateGlb("{ \"asset\": "u8.ToArray()), [], out error));
        Assert.StartsWith("  The model that Blender wrote can't be read: ", error, StringComparison.Ordinal);
    }

    private static byte[] GetView(
        byte[] binary,
        JsonArray views,
        int index)
    {
        var view = views[index]!;
        return binary.AsSpan(view["byteOffset"]!.GetValue<int>(), view["byteLength"]!.GetValue<int>()).ToArray();
    }

    // Checks the header and chunks of a .glb file, and returns its JSON and binary chunk
    private static (JsonObject Root, byte[] Binary) ReadGlb(byte[] glb)
    {
        Assert.Equal(Magic, BinaryPrimitives.ReadUInt32LittleEndian(glb));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(4)));
        Assert.Equal(glb.Length, BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(8)));
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        Assert.Equal(JsonChunkType, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(16)));
        var binaryStart = 20 + jsonLength;
        var binaryLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(binaryStart));
        Assert.Equal(BinaryChunkType, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(binaryStart + 4)));
        // Chunks are a multiple of 4 bytes long, and the binary chunk is the last
        Assert.True(jsonLength % 4 == 0 && binaryLength % 4 == 0, $"The chunks are {jsonLength} and {binaryLength} bytes long");
        Assert.Equal(glb.Length, binaryStart + 8 + binaryLength);
        var root = Assert.IsType<JsonObject>(JsonNode.Parse(glb.AsSpan(20, jsonLength)));
        return (root, glb.AsSpan(binaryStart + 8, binaryLength).ToArray());
    }

    /// <summary>
    ///     A model's buffer views, of PNG images and other bytes, in one buffer: its JSON names them.
    /// </summary>
    private sealed class TestModel
    {
        private readonly JsonArray _images = [];
        private readonly TestRandom _random = new(1);

        /// <summary>
        ///     Gets the bytes of each buffer view.
        /// </summary>
        public List<byte[]> Views { get; } = [];

        /// <summary>
        ///     Gets the buffer view of each image.
        /// </summary>
        public List<int> ImageViews { get; } = [];

        public int AddView(byte[] bytes)
        {
            Views.Add(bytes);
            return Views.Count - 1;
        }

        // A PNG image of random pixels
        public int AddImage(
            string name,
            int width,
            int height)
        {
            var pixels = new byte[width * height * 4];
            _random.NextBytes(pixels);
            using var file = new MemoryStream();
            Png.Write(file, width, height, pixels);
            return AddImage(name, "image/png", file.ToArray());
        }

        public int AddImage(
            string name,
            string mediaType,
            byte[] bytes)
        {
            var view = AddView(bytes);
            ImageViews.Add(view);
            _images.Add(new JsonObject { ["name"] = name, ["mimeType"] = mediaType, ["bufferView"] = view });
            return _images.Count - 1;
        }

        // The JSON, with the images, the buffer views, and the buffer, which the views fill one after the other, each from a multiple of 4
        public JsonObject CreateJson(string json)
        {
            var root = JsonNode.Parse(json)!.AsObject();
            var views = new JsonArray();
            var length = 0;
            foreach (var view in Views)
            {
                views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = length, ["byteLength"] = view.Length });
                length = (length + view.Length + 3) / 4 * 4;
            }

            if (Views.Count > 0)
            {
                root["images"] = _images.DeepClone();
                root["bufferViews"] = views;
                root["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = length });
            }

            return root;
        }

        public byte[] CreateGlb(JsonObject root)
        {
            return CreateGlb(Encoding.UTF8.GetBytes(root.ToJsonString()));
        }

        // A .glb file: its header, the JSON padded with spaces, and the views padded with zeros, in a binary chunk when there are any
        public byte[] CreateGlb(byte[] json)
        {
            using var binary = new MemoryStream();
            foreach (var view in Views)
            {
                binary.Write(view);
                binary.Write(new byte[(4 - (view.Length % 4)) % 4]);
            }

            var jsonLength = (json.Length + 3) / 4 * 4;
            var binaryChunkLength = binary.Length > 0 ? 8 + (int)binary.Length : 0;
            var glb = new byte[12 + 8 + jsonLength + binaryChunkLength];
            BinaryPrimitives.WriteUInt32LittleEndian(glb, Magic);
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 2);
            BinaryPrimitives.WriteInt32LittleEndian(glb.AsSpan(8), glb.Length);
            BinaryPrimitives.WriteInt32LittleEndian(glb.AsSpan(12), jsonLength);
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), JsonChunkType);
            glb.AsSpan(20, jsonLength).Fill((byte)' ');
            json.CopyTo(glb, 20);
            if (binaryChunkLength > 0)
            {
                var binaryStart = 20 + jsonLength;
                BinaryPrimitives.WriteInt32LittleEndian(glb.AsSpan(binaryStart), (int)binary.Length);
                BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(binaryStart + 4), BinaryChunkType);
                binary.ToArray().CopyTo(glb, binaryStart + 8);
            }

            return glb;
        }
    }
}
