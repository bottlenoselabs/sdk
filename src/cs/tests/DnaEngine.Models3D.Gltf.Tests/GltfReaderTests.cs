// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

/// <summary>
///     Reading .glb files: two that Assetyard cooked from src/cs/tests/Assetyard/Models, and small ones made here.
/// </summary>
public sealed class GltfReaderTests
{
    private static readonly Vector3[] Triangle = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY];

    [Fact]
    public void ReadsACookedModel()
    {
        var model = GltfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", "Crate.glb")));
        var part = Assert.Single(model.Parts);
        Assert.Equal("Crate", part.Name);
        Assert.Equal("Wood", part.Material.Name);
        Assert.Equal(0.45f, part.Material.BaseColor.R, 0.001f);
        Assert.Equal(0.8f, part.Material.Roughness, 0.001f);
        Assert.Equal(92 * 3, part.IndexCount);
        Assert.Empty(model.Ignored);

        // 1 by 1 by 1, on the ground. Up is Z in Blender, and Y here
        AssertClose(new Vector3(-0.5f, 0, -0.5f), model.BoundsMin);
        AssertClose(new Vector3(0.5f, 1, 0.5f), model.BoundsMax);

        // Faces are counterclockwise, the way their normals say
        for (var i = 0; i < model.Indices.Length; i += 3)
        {
            var (a, b, c) = (model.Vertices[model.Indices[i]], model.Vertices[model.Indices[i + 1]], model.Vertices[model.Indices[i + 2]]);
            Assert.True(Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), a.Normal + b.Normal + c.Normal) >= 0);
        }
    }

    [Fact]
    public void ReadsACharacter()
    {
        var model = GltfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", "Worm.glb")));
        Assert.Equal("Body", Assert.Single(model.Parts).Name);
        Assert.Empty(model.Ignored);
        Assert.Equal(4, model.Joints.Length);
        Assert.Equal(["Stretch", "Wiggle"], model.Animations.Select(animation => animation.Name).Order());
        Assert.All(model.Animations, animation => Assert.Equal(1, animation.Duration.TotalSeconds, 0.001));
        Assert.All(model.Vertices, vertex => Assert.InRange(vertex.Weights.X + vertex.Weights.Y + vertex.Weights.Z + vertex.Weights.W, 65533, 65537));
        Assert.Equal(0, model.BoundsMin.Y, 0.001f);
        Assert.Equal(2, model.BoundsMax.Y, 0.001f);
    }

    [Fact]
    public void ReadsTextures()
    {
        var model = GltfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", "Textured.glb")));
        Assert.Empty(model.Ignored);
        var materials = model.Parts.ToDictionary(part => part.Name, part => part.Material);
        Assert.Equal(("Quarters", (64, 64)), GetImage("Png"));
        Assert.Equal(("Checks", (64, 64)), GetImage("Jpeg"));
        Assert.Equal(("Holes", (32, 32)), GetImage("Holes"));

        // Blender's Closest and Linear
        Assert.Equal(GpuSamplerFilterMode.Nearest, materials["Jpeg"].Sources.BaseColor!.Sampler.Magnification);
        Assert.Equal(GltfReader.DefaultSampler, materials["Png"].Sources.BaseColor!.Sampler);
        Assert.Equal((GpuModelAlphaMode.Opaque, GpuModelAlphaMode.Mask), (materials["Png"].AlphaMode, materials["Holes"].AlphaMode));
        Assert.Null(materials["Png"].Sources.Normal);

        // The top of a texture is at 0, and Y is up in the model
        Assert.All(
            model.Indices.Select(index => model.Vertices[index]),
            vertex => Assert.Equal(1 - vertex.Position.Y, vertex.TexCoord.Y, 0.001f));

        (string Name, (int Width, int Height) Size) GetImage(string part)
        {
            var image = model.Images[materials[part].Sources.BaseColor!.Image];
            return (image.Name, GltfImageDecoder.GetSize(image));
        }
    }

    [Fact]
    public void ReadsHowTexturesAreUsed()
    {
        var model = Read(Triangle, """
            "nodes": [{ "mesh": 0 }],
            "materials": [{
              "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 }, "metallicRoughnessTexture": { "index": 1 } },
              "normalTexture": { "index": 0, "scale": 0.5 },
              "occlusionTexture": { "index": 0, "texCoord": 1, "strength": 0.25 },
              "emissiveTexture": { "index": 0, "extensions": { "KHR_texture_transform": { "scale": [2, 2] } } }
            }],
            "textures": [{ "source": 1, "sampler": 0 }, { "extensions": { "EXT_texture_webp": { "source": 0 } } }],
            "samplers": [{ "minFilter": 9729, "wrapS": 33071, "wrapT": 33648 }],
            "images": [{}, { "bufferView": 0, "mimeType": "image/png" }]
            """);
        var material = model.Materials[0];
        Assert.Equal((0.5f, 0.25f), (material.NormalScale, material.OcclusionStrength));
        Assert.Equal(material.Sources.BaseColor, material.Sources.Normal);
        Assert.Equal("1", Assert.Single(model.Images).Name);
        var sampler = material.Sources.BaseColor!.Sampler;
        Assert.Equal((GpuSamplerAddressMode.ClampToEdge, GpuSamplerAddressMode.MirroredRepeat), (sampler.AddressU, sampler.AddressV));
        Assert.Equal((GpuSamplerFilterMode.Linear, false), (sampler.Minification, sampler.HasMipmaps));

        // Those that would look wrong are left out, and say so
        Assert.Null(material.Sources.MetallicRoughness ?? material.Sources.Occlusion ?? material.Sources.Emissive);
        Assert.Equal(3, model.Ignored.Length);
    }

    [Fact]
    public void ReadsTexturesThatAssetyardCompressed()
    {
        // As ModelTextures in Assetyard writes them: the extension's image, which is a cooked texture, in place of the texture's own
        var model = Read(Triangle, """
            "nodes": [{ "mesh": 0 }],
            "materials": [{ "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }, "normalTexture": { "index": 1 } }],
            "textures": [{ "extensions": { "DNAENGINE_texture": { "source": 0 } } }, { "source": 1 }],
            "images": [{ "bufferView": 0, "mimeType": "image/vnd.dnaengine.texture", "name": "Glow" }, { "bufferView": 0, "mimeType": "image/png" }],
            "extensionsUsed": ["DNAENGINE_texture"],
            "extensionsRequired": ["DNAENGINE_texture"]
            """);
        Assert.Empty(model.Ignored);
        var sources = model.Materials[0].Sources;
        Assert.Equal(("Glow", true), (model.Images[sources.BaseColor!.Image].Name, model.Images[sources.BaseColor.Image].IsCookedTexture));
        Assert.False(model.Images[sources.Normal!.Image].IsCookedTexture);
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xD9, 0, 0, 0 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })]
    public void ImagesThatAreNotImagesSaySo(byte[] file)
    {
        Assert.Contains("Cat", Assert.Throws<InvalidDataException>(() => GltfImageDecoder.GetSize(new GltfImage("Cat", file))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ObjectsMoveWithTheirParents()
    {
        var model = Read(Triangle, """
            "nodes": [
              { "name": "Parent", "translation": [10, 0, 0], "rotation": [0, 0, 0.70710678, 0.70710678], "children": [1] },
              { "name": "Child", "mesh": 0, "translation": [1, 0, 0], "scale": [2, 2, 2] }
            ]
            """);
        // The child's (1, 0, 0) is scaled to 2, moved to 3, turned a quarter to (0, 3), and moved to (10, 3)
        AssertClose(new Vector3(10, 3, 0), Vector3.Transform(Vector3.UnitX, Assert.Single(model.Parts).Transform));
    }

    [Fact]
    public void MatricesAreTheSameAsTranslations()
    {
        var model = Read(Triangle, """ "nodes": [{ "mesh": 0, "matrix": [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 5, 6, 7, 1] }] """);
        AssertClose(new Vector3(5, 6, 7), model.BoundsMin);
    }

    [Fact]
    public void ObjectsShareAMeshAndMirroredOnesTurnTheirFacesAround()
    {
        var model = Read(Triangle, """ "nodes": [{ "mesh": 0 }, { "mesh": 0 }, { "mesh": 0, "scale": [-1, 1, 1] }] """);
        Assert.Equal([0, 0, 3], model.Parts.Select(part => part.FirstIndex));
        var (a, b, c) = (model.Vertices[model.Indices[3]].Position, model.Vertices[model.Indices[4]].Position, model.Vertices[model.Indices[5]].Position);
        Assert.Equal(-Vector3.UnitZ, Vector3.Normalize(Vector3.Cross(b - a, c - a)));
    }

    [Fact]
    public void MissingNormalsColorsAndMaterialsHaveDefaults()
    {
        var model = Read(Triangle, """ "nodes": [{ "mesh": 0 }] """);
        Assert.All(model.Vertices, vertex => Assert.Equal((Vector3.UnitZ, Vector4.One), (vertex.Normal, vertex.Color)));
        Assert.Equal((1f, 1f), (model.Parts[0].Material.Metallic, model.Parts[0].Material.BaseColor.R));
    }

    [Fact]
    public void ReadsSparseMorphTargets()
    {
        // Only the last corner moves, by (0, 0, 1). The first object has half of that, as its mesh says, and the second all of it
        Vector3[] numbers = [.. Triangle, Vector3.UnitZ];
        byte[] binary = [.. MemoryMarshal.AsBytes(numbers.AsSpan()), 2, 0];
        var model = ReadFile(binary, """
            "bufferViews": [{ "buffer": 0, "byteLength": 36 }, { "buffer": 0, "byteOffset": 36, "byteLength": 12 }, { "buffer": 0, "byteOffset": 48, "byteLength": 2 }],
            "accessors": [
              { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
              { "componentType": 5126, "count": 3, "type": "VEC3", "sparse": {
                "count": 1, "indices": { "bufferView": 2, "componentType": 5123 }, "values": { "bufferView": 1 } } }
            ],
            "meshes": [{
              "primitives": [{ "attributes": { "POSITION": 0 }, "targets": [{ "POSITION": 1 }] }],
              "weights": [0.5],
              "extras": { "targetNames": ["Up"] }
            }],
            "nodes": [{ "mesh": 0 }, { "mesh": 0, "weights": [1] }]
            """);
        Assert.Equal([1, 4], model.Parts.Select(part => part.FirstMorphVertex));
        Assert.Equal([0u, 1u, 2u], model.Vertices.Select(vertex => vertex.MorphVertex));
        Assert.Equal(1, model.BoundsMax.Z);
        Assert.Empty(model.Ignored);

        var pose = new GltfPose(model);
        var offsets = new GpuModelMorphOffset[model.MorphOffsetCount];
        pose.GetMorphOffsets(offsets);
        Assert.Equal([0, 0, 0, 0.5f, 0, 0, 1], offsets.Select(offset => offset.Position.Z));
        // The triangle has no normals, so they're those of its flat face, which tilts
        AssertClose(Vector3.Normalize(new Vector3(0, -1, 1)), model.Vertices[0].Normal + offsets[4].Normal);

        Assert.False(pose.TrySetMorphTarget("Down", 1));
        Assert.True(pose.TrySetMorphTarget("Up", 0));
        pose.GetMorphOffsets(offsets);
        Assert.All(offsets, offset => Assert.Equal(default, offset));
    }

    [Fact]
    public void ReadsLevelsOfDetail()
    {
        // A square, and a level of detail of one of its triangles, a quarter from it. One object is twice as large, so its error is
        // too; and the other is mirrored, so its triangles are turned around
        var binary = MakeSquare([0, 1, 2]);
        var json = """
            "bufferViews": [
              { "buffer": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 48 },
              { "buffer": 0, "byteOffset": 96, "byteLength": 24 }, { "buffer": 0, "byteOffset": 120, "byteLength": 12 }
            ],
            "accessors": [
              { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3" }, { "bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3" },
              { "bufferView": 2, "componentType": 5125, "count": 6, "type": "SCALAR" }, { "bufferView": 3, "componentType": 5125, "count": 3, "type": "SCALAR" }
            ],
            "meshes": [{
              "primitives": [{
                "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 2,
                "extensions": { "DNAENGINE_lod": { "levels": [{ "indices": 3, "error": 0.25 }] } }
              }]
            }],
            "nodes": [{ "mesh": 0, "scale": [2, 2, 2] }, { "mesh": 0, "scale": [-1, 1, 1] }],
            "extensionsUsed": ["DNAENGINE_lod"]
            """;
        var model = ReadFile(binary, json);
        Assert.Empty(model.Ignored);
        GpuModelLevelOfDetail[] larger = [new(0, 6, 0), new(6, 3, 0.5f)];
        GpuModelLevelOfDetail[] mirrored = [new(9, 6, 0), new(15, 3, 0.25f)];
        Assert.Equal(larger, model.Parts[0].LevelsOfDetail);
        Assert.Equal(mirrored, model.Parts[1].LevelsOfDetail);
        uint[] levelIndices = [0, 1, 2, 4, 6, 5];
        Assert.Equal(levelIndices, model.Indices[6..9].Concat(model.Indices[15..18]));
        AssertClose(new Vector3(2, 2, 0), model.Parts[0].BoundsMax);
        AssertClose(new Vector3(-1, 0, 0), model.Parts[1].BoundsMin);

        // An error that isn't one, and a vertex that the square doesn't have
        Assert.Throws<InvalidDataException>(() => ReadFile(binary, json.Replace("0.25", "-1", StringComparison.Ordinal)));
        Assert.Throws<InvalidDataException>(() => ReadFile(MakeSquare([0, 1, 4]), json));
    }

    [Theory]
    [InlineData("KHR_meshopt_compression")]
    [InlineData("EXT_meshopt_compression")]
    public void ReadsCompressedMeshes(string extension)
    {
        // The square's triangles compressed: three new vertices, from the table, and the last edge with a new vertex. The buffer view is
        // where they'd be decompressed to, in a buffer without bytes
        byte[] triangles = [0xe1, 0xf0, 0x00, .. new byte[16]];
        var binary = MakeSquare([])[..96].Concat(triangles).ToArray();
        var json = $$"""
            "bufferViews": [
              { "buffer": 0, "byteLength": 48 }, { "buffer": 0, "byteOffset": 48, "byteLength": 48 },
              { "buffer": 1, "byteLength": 12, "extensions": { "{{extension}}": {
                "buffer": 0, "byteOffset": 96, "byteLength": 19, "byteStride": 2, "count": 6, "mode": "TRIANGLES" } } }
            ],
            "accessors": [
              { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3" }, { "bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3" },
              { "bufferView": 2, "componentType": 5123, "count": 6, "type": "SCALAR" }
            ],
            "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 2 }] }],
            "nodes": [{ "mesh": 0 }],
            "extensionsUsed": ["{{extension}}"],
            "extensionsRequired": ["{{extension}}"]
            """;
        var fallbackBuffer = $$""", { "byteLength": 12, "extensions": { "{{extension}}": { "fallback": true } } }""";
        var model = ReadFile(binary, json, fallbackBuffer);
        Assert.Empty(model.Ignored);
        Assert.Equal([0u, 1, 2, 0, 2, 3], model.Indices);

        // Damaged: the first triangle has an edge from before it
        binary[97] = 0x10;
        Assert.Contains("compressed buffer view", Assert.Throws<InvalidDataException>(() => ReadFile(binary, json, fallbackBuffer)).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(""" "nodes": [{ "mesh": 0, "children": [0] }], "scenes": [{ "nodes": [0] }] """, "in a loop")]
    [InlineData(""" "nodes": [{ "mesh": 1 }] """, "damaged")]
    [InlineData(""" "nodes": [{ "name": "Empty" }] """, "no meshes")]
    [InlineData(""" "nodes": [{ "mesh": 0 }], "extensionsRequired": ["KHR_draco_mesh_compression"] """, "KHR_draco_mesh_compression")]
    [InlineData(""" "nodes": [{ "mesh": 0 }], "extensionsRequired": ["DNAENGINE_texture", "KHR_draco_mesh_compression"] """, "supported: KHR_draco_mesh_compression.")]
    public void InvalidFilesSayWhatIsWrong(string json, string message)
    {
        Assert.Contains(message, Assert.Throws<InvalidDataException>(() => Read(Triangle, json)).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Crate.glb")]
    [InlineData("Worm.glb")]
    [InlineData("Textured.glb")]
    [InlineData("Jelly.glb")]
    public void DamagedFilesOnlyThrowInvalidData(string name)
    {
        Assert.Throws<InvalidDataException>(() => GltfReader.Read("not a model"u8.ToArray()));

        // Cut off, or with any one byte changed: either still a model, or an error that TryLoadModel logs
        var file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", name));
#pragma warning disable CA5394 // Not for security: the same bytes each time
        var random = new Random(1);
        for (var i = 0; i < 3000; i++)
        {
            var damaged = i % 3 == 0 ? file[..random.Next(file.Length)] : [.. file];
            if (damaged.Length == file.Length)
            {
                // Mostly in the JSON, at the start
                damaged[random.Next(i % 3 == 1 ? 5000 : file.Length)] = (byte)random.Next(256);
            }
#pragma warning restore CA5394

            try
            {
                var model = GltfReader.Read(damaged);
                Assert.All(model.Indices, index => Assert.True(index < model.Vertices.Length));
                Assert.All(model.Vertices, vertex => Assert.True(vertex.Joints.X < model.Joints.Length && vertex.Joints.W < model.Joints.Length));

                // What was read can be played too
                var pose = new GltfPose(model);
                foreach (var animation in model.Animations)
                {
                    Assert.True(pose.TryBlend(animation.Name, TimeSpan.FromSeconds(0.3), 0.5f, true));
                }

                pose.GetJoints(new GpuModelJoint[model.Joints.Length]);
                pose.GetMorphOffsets(new GpuModelMorphOffset[model.MorphOffsetCount]);
                Assert.All(model.Parts, part => Assert.True(
                    part.FirstMorphVertex + model.Vertices[model.Indices[part.FirstIndex]].MorphVertex < model.MorphOffsetCount));
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.001f, $"Expected {expected}, got {actual}");
    }

    // A .glb file with one mesh of these positions, and json for the rest
    private static GltfModel Read(Vector3[] positions, string json)
    {
        var binary = MemoryMarshal.AsBytes(positions.AsSpan()).ToArray();
        return ReadFile(binary, $$"""
              "bufferViews": [{ "buffer": 0, "byteLength": {{binary.Length}} }],
              "accessors": [{ "bufferView": 0, "componentType": 5126, "count": {{positions.Length}}, "type": "VEC3" }],
              "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0 } }] }],
              {{json}}
            """);
    }

    // The positions and normals of a square of two triangles, facing Z, and other indices after them
    private static byte[] MakeSquare(uint[] moreIndices)
    {
        Vector3[] positions = [Vector3.Zero, Vector3.UnitX, new(1, 1, 0), Vector3.UnitY];
        Vector3[] normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ];
        uint[] indices = [0, 1, 2, 0, 2, 3, .. moreIndices];
        return [.. MemoryMarshal.AsBytes(positions.AsSpan()), .. MemoryMarshal.AsBytes(normals.AsSpan()), .. MemoryMarshal.AsBytes(indices.AsSpan())];
    }

    private static GltfModel ReadFile(
        byte[] binary,
        string json,
        string moreBuffers = "")
    {
        var text = $$"""
            {
              "asset": { "version": "2.0" },
              "buffers": [{ "byteLength": {{binary.Length}} }{{moreBuffers}}],
              {{json}}
            }
            """;
        var jsonBytes = Encoding.UTF8.GetBytes(text);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("glTF"u8);
        writer.Write(2);
        writer.Write(12 + 8 + jsonBytes.Length + 8 + binary.Length);
        writer.Write(jsonBytes.Length);
        writer.Write("JSON"u8);
        writer.Write(jsonBytes);
        writer.Write(binary.Length);
        writer.Write("BIN\0"u8);
        writer.Write(binary);
        return GltfReader.Read(stream.ToArray());
    }
}
