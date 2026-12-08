// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Optimizing the meshes of cooked models: DNA Engine reads what it read before, as precisely as Assetyard keeps it, with levels of
///     detail, in fewer bytes. The models are those of DNA Engine's tests, and balls made here. Needs meshoptimizer next to the tests
///     (ext/build-meshoptimizer.sh), and is skipped without it.
/// </summary>
public sealed class ModelMeshesTests
{
    // How far a normal or a color can be from what it was: it has 12 bits, and the conversions round a little more
    private const float NormalTolerance = 0.002f;
    private const float ColorTolerance = 0.002f;

    [Theory]
    [InlineData("Crate.glb")]
    [InlineData("Jelly.glb")]
    [InlineData("Textured.glb")]
    [InlineData("Worm.glb")]
    public void TheEngineReadsWhatItReadBefore(string name)
    {
        Assert.SkipUnless(MeshCompressionTests.HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", name));
        var warnings = new List<string>();

        var optimized = ModelMeshes.Optimize(file, warnings, out var error);

        Assert.Null(error);
        Assert.NotNull(optimized);
        Assert.Empty(warnings);
        CheckJson(file, optimized);
        var before = GltfReader.Read(file);
        var after = GltfReader.Read(optimized);
        Assert.Empty(after.Ignored);
        var corners = MatchTriangles(before, after);
        ComparePoses(before, after, corners);
        Assert.All(after.Parts, part => CheckLevelsOfDetail(after, part));

        // Once is enough
        Assert.Same(optimized, ModelMeshes.Optimize(optimized, warnings, out error));
        Assert.Equal([$"  Its meshes aren't optimized: it uses {ModelMeshes.CompressionExtension}"], warnings);
    }

    [Fact]
    public void MakesLevelsOfDetail()
    {
        Assert.SkipUnless(MeshCompressionTests.HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        // In a random order, which the GPU's vertex cache likes least
        var inOrder = MakeBall(64, 32);
        var random = new TestRandom(1);
        var triangles = Enumerable.Range(0, inOrder.Indices.Length / 3).OrderBy(_ => random.Next(int.MaxValue)).ToArray();
        var ball = inOrder with { Indices = [.. triangles.SelectMany(triangle => inOrder.Indices.AsSpan(triangle * 3, 3).ToArray())] };
        var glb = MakeGlb(ball, string.Empty);

        var optimized = ModelMeshes.Optimize(glb, [], out var error);

        Assert.Null(error);
        Assert.NotNull(optimized);
        CheckJson(glb, optimized);

        // With five levels of detail more, whose triangles take nearly as many bytes as the ball's own: their vertices are in the
        // order that the coarsest uses them, as meshoptimizer advises, which compresses the finer ones less
        Assert.True(optimized.Length < glb.Length * 2 / 5, $"{glb.Length} bytes are {optimized.Length}");
        var model = GltfReader.Read(optimized);
        MatchTriangles(GltfReader.Read(glb), model);
        var part = Assert.Single(model.Parts);
        CheckLevelsOfDetail(model, part);

        // Halved until 64 triangles or so are left: 3968, 1984, 992, 496, 248 and 124
        Assert.Equal(6, part.LevelsOfDetail.Length);
        var vertices = model.VertexArrays.SelectMany(array => array).ToArray();
        var indices = model.IndexArrays.SelectMany(array => array).ToArray();
        foreach (var level in part.LevelsOfDetail)
        {
            // As far inside the ball as the error says, at most, and the ones before it nearly as far
            for (var i = level.FirstIndex; i < level.FirstIndex + level.IndexCount; i += 3)
            {
                var center = (vertices[indices[i]].Position + vertices[indices[i + 1]].Position + vertices[indices[i + 2]].Position) / 3;
                Assert.InRange(center.Length(), 1 - (2 * level.Error) - 0.01f, 1.001f);
            }
        }

        Assert.InRange(part.LevelsOfDetail[^1].Error, 0.01f, 0.5f);

        // The vertices at each pole are the same, so they're one; and each is shaded about once, where it was nearly three times
        Assert.Equal(ball.Positions.Length - (2 * 64), vertices.Length);
        var shuffled = MeshOptimizer.AnalyzeVertexCache(ball.Indices, ball.Positions.Length);
        var ordered = MeshOptimizer.AnalyzeVertexCache(indices.AsSpan(part.FirstIndex, part.IndexCount), vertices.Length);
        Assert.True(ordered < 1 && shuffled > 2, $"Each triangle shades {ordered} vertices, and in a random order {shuffled}");
    }

    [Fact]
    public void PrimitivesThatShareVerticesAreOnlyCompressed()
    {
        Assert.SkipUnless(MeshCompressionTests.HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        // Two halves of a ball with the same vertices, as other programs than Blender write two materials; and a morph target that
        // moves one of them, which glTF calls sparse
        var ball = MakeBall(16, 8);
        var half = ball.Indices.Length / 6 * 3;
        var glb = MakeGlb(
            ball,
            """
            "meshes": [{
              "primitives": [
                { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 3, "targets": [{ "POSITION": 4 }] },
                { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 5, "targets": [{ "POSITION": 4 }] }
              ],
              "weights": [0.5]
            }]
            """,
            BitConverter.GetBytes((ushort)(ball.Positions.Length / 2)),
            MemoryMarshal.AsBytes(new[] { Vector3.UnitZ }.AsSpan()).ToArray());
        glb = ChangeJson(glb, root =>
        {
            var accessors = root["accessors"]!.AsArray();
            accessors[3]!["count"] = half;
            accessors.Add(new JsonObject
            {
                ["componentType"] = GltfAccessors.Float,
                ["count"] = ball.Positions.Length,
                ["type"] = "VEC3",
                ["sparse"] = new JsonObject
                {
                    ["count"] = 1,
                    ["indices"] = new JsonObject { ["bufferView"] = 4, ["componentType"] = GltfAccessors.UnsignedShort },
                    ["values"] = new JsonObject { ["bufferView"] = 5 }
                }
            });
            accessors.Add(new JsonObject
            {
                ["bufferView"] = 3,
                ["byteOffset"] = half * sizeof(uint),
                ["componentType"] = GltfAccessors.UnsignedInt,
                ["count"] = ball.Indices.Length - half,
                ["type"] = "SCALAR"
            });
        });

        var optimized = ModelMeshes.Optimize(glb, [], out var error);

        Assert.Null(error);
        Assert.NotNull(optimized);
        CheckJson(glb, optimized);
        var (root, _) = Glb.Read(optimized);
        Assert.Equal(6, root["accessors"]!.AsArray().Count);
        Assert.Null(root["accessors"]![4]!["sparse"]);
        Assert.DoesNotContain(ModelMeshes.LevelsOfDetailExtension, GetStrings(root, "extensionsUsed"));
        var before = GltfReader.Read(glb);
        var after = GltfReader.Read(optimized);
        Assert.Equal(2, after.Morphs.Length);
        Assert.Equal(before.Morphs.SelectMany(morph => morph.Targets.Single()), after.Morphs.SelectMany(morph => morph.Targets.Single()));
        ComparePoses(before, after, MatchTriangles(before, after));
    }

    [Fact]
    public void ModelsThatCantBeOptimizedStayTheSame()
    {
        // Without accessors, there's nothing to optimize
        var warnings = new List<string>();
        var glb = MakeGlb(MakeBall(4, 2), string.Empty);
        var empty = ChangeJson(glb, root => root.Remove("accessors"));
        Assert.Same(empty, ModelMeshes.Optimize(empty, warnings, out var error));
        Assert.Null(error);
        Assert.Empty(warnings);

        // Data in another file, which only a .gltf file has; and meshes that another extension compressed
        var otherFile = ChangeJson(glb, root => root["buffers"]![0]!["uri"] = "Ball.bin");
        Assert.Same(otherFile, ModelMeshes.Optimize(otherFile, warnings, out error));
        var draco = ChangeJson(glb, root => root["extensionsUsed"] = new JsonArray("KHR_draco_mesh_compression"));
        Assert.Same(draco, ModelMeshes.Optimize(draco, warnings, out error));
        string[] expected =
        [
            "  Its meshes aren't optimized: its data isn't all in the .glb file",
            "  Its meshes aren't optimized: it uses KHR_draco_mesh_compression"
        ];
        Assert.Equal(expected, warnings);
        Assert.Null(error);
    }

    [Fact]
    public void RefusesWhatIsntAModel()
    {
        Assert.Null(ModelMeshes.Optimize("not a model"u8.ToArray(), [], out var error));
        Assert.Equal("  The model's meshes can't be optimized: it isn't binary glTF 2.0", error);

        // An accessor of a buffer view that isn't there
        Assert.SkipUnless(MeshCompressionTests.HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var glb = ChangeJson(MakeGlb(MakeBall(4, 2), string.Empty), root => root["accessors"]![0]!["bufferView"] = 9);
        Assert.Null(ModelMeshes.Optimize(glb, [], out error));
        Assert.StartsWith("  The model's meshes can't be optimized: ", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEngineKnowsTheExtension()
    {
        Assert.Equal(ModelMeshes.LevelsOfDetailExtension, GltfReader.LevelsOfDetailExtension);
    }

    // The extensions that the model needs, the fallback buffer that compressed buffer views are in, and the images as they were
    private static void CheckJson(byte[] file, byte[] optimized)
    {
        var (original, originalBinary) = Glb.Read(file);
        var (root, binary) = Glb.Read(optimized);
        // Integers for normals or tangents need KHR_mesh_quantization, and levels of detail can be ignored
        var required = GetStrings(root, "extensionsRequired");
        var primitives = root["meshes"]!.AsArray().SelectMany(mesh => mesh!["primitives"]!.AsArray()).ToList();
        var accessors = root["accessors"]!.AsArray();
        var isQuantized = primitives
            .SelectMany(primitive => primitive!["attributes"]!.AsObject())
            .Any(attribute => attribute.Key is "NORMAL" or "TANGENT" && accessors[attribute.Value!.GetValue<int>()]!["componentType"]!.GetValue<int>() != GltfAccessors.Float);
        var hasLevels = primitives.Any(primitive => primitive!["extensions"]?[ModelMeshes.LevelsOfDetailExtension] != null);
        Assert.Contains(ModelMeshes.CompressionExtension, required);
        Assert.Equal(isQuantized, required.Contains(ModelMeshes.QuantizationExtension));
        Assert.Equal(hasLevels, GetStrings(root, "extensionsUsed").Contains(ModelMeshes.LevelsOfDetailExtension));
        Assert.DoesNotContain(ModelMeshes.LevelsOfDetailExtension, required);

        var buffers = root["buffers"]!.AsArray();
        Assert.Equal(2, buffers.Count);
        // The binary chunk is padded to a multiple of 4 bytes
        Assert.InRange(binary.Length - buffers[0]!["byteLength"]!.GetValue<int>(), 0, 3);
        Assert.True(buffers[1]!["extensions"]![ModelMeshes.CompressionExtension]!["fallback"]!.GetValue<bool>());
        Assert.Null(buffers[1]!["uri"]);
        var fallbackLength = buffers[1]!["byteLength"]!.GetValue<int>();
        foreach (var view in root["bufferViews"]!.AsArray())
        {
            // Compressed ones are where they'd be decompressed to in the fallback buffer, and their bytes are in the binary chunk
            var compression = view!["extensions"]?[ModelMeshes.CompressionExtension];
            var (buffer, bufferLength) = compression == null ? (0, binary.Length) : (1, fallbackLength);
            Assert.Equal(buffer, view["buffer"]!.GetValue<int>());
            Assert.InRange(view["byteOffset"]!.GetValue<int>() + view["byteLength"]!.GetValue<int>(), 0, bufferLength);
            if (compression != null)
            {
                Assert.Equal(0, compression["buffer"]!.GetValue<int>());
                Assert.Equal(0, compression["byteOffset"]!.GetValue<int>() % 4);
                Assert.InRange(compression["byteOffset"]!.GetValue<int>() + compression["byteLength"]!.GetValue<int>(), 0, binary.Length);

                // Not the COLOR filter, which Blender 5.3 decodes as the EXPONENTIAL one, so cooked models import into Blender as they are
                Assert.NotEqual("COLOR", compression["filter"]?.GetValue<string>());
            }
        }

        var images = root["images"] as JsonArray ?? [];
        var originalImages = original["images"] as JsonArray ?? [];
        Assert.Equal(originalImages.Count, images.Count);
        for (var i = 0; i < images.Count; i++)
        {
            Assert.Equal(GetImage(original, originalBinary, i), GetImage(root, binary, i));
        }
    }

    // Each triangle of each part is where it was, with the same vertices, and can start at another corner; and each vertex has what it
    // had, as precisely as Assetyard keeps it. Returns each part's vertices before and after
    private static List<(int Part, int Before, int After)> MatchTriangles(GltfModel before, GltfModel after)
    {
        Assert.Equal(
            before.Parts.Select(part => (part.Name, part.Material.Name, part.IndexCount, part.FirstJoint)),
            after.Parts.Select(part => (part.Name, part.Material.Name, part.IndexCount, part.FirstJoint)));
        var verticesBefore = before.VertexArrays.SelectMany(array => array).ToArray();
        var verticesAfter = after.VertexArrays.SelectMany(array => array).ToArray();
        var indicesBefore = before.IndexArrays.SelectMany(array => array).ToArray();
        var indicesAfter = after.IndexArrays.SelectMany(array => array).ToArray();
        var corners = new List<(int Part, int Before, int After)>();
        for (var part = 0; part < before.Parts.Length; part++)
        {
            var (partBefore, partAfter) = (before.Parts[part], after.Parts[part]);
            AssertClose(partBefore.BoundsMin, partAfter.BoundsMin, 0.001f);
            AssertClose(partBefore.BoundsMax, partAfter.BoundsMax, 0.001f);

            // Positions keep 17 bits relative to their largest component, and triangles are found by where their centers are
            var range = indicesBefore.AsSpan(partBefore.FirstIndex, partBefore.IndexCount).ToArray();
            var size = range.Max(index => GetLargestComponent(verticesBefore[index].Position));
            var tolerance = MathF.Max(size, 1e-3f) * 1e-4f;
            var cellSize = MathF.Max(size, 1e-3f) / 64;
            var cells = new Dictionary<(int, int, int), List<int>>();
            for (var i = partBefore.FirstIndex; i < partBefore.FirstIndex + partBefore.IndexCount; i += 3)
            {
                var cell = GetCell(GetCenter(verticesBefore, indicesBefore, i), cellSize);
                if (!cells.TryGetValue(cell, out var triangles))
                {
                    triangles = [];
                    cells.Add(cell, triangles);
                }

                triangles.Add(i);
            }

            var isFound = new HashSet<int>();
            for (var i = partAfter.FirstIndex; i < partAfter.FirstIndex + partAfter.IndexCount; i += 3)
            {
                var (x, y, z) = GetCell(GetCenter(verticesAfter, indicesAfter, i), cellSize);
                var found = -1;
                var rotation = 0;
                for (var cell = 0; cell < 27 && found < 0; cell++)
                {
                    var neighbor = (x + (cell % 3) - 1, y + (cell / 3 % 3) - 1, z + (cell / 9) - 1);
                    foreach (var triangle in cells.GetValueOrDefault(neighbor) ?? [])
                    {
                        rotation = Enumerable.Range(0, 3).FirstOrDefault(
                            turn => Enumerable.Range(0, 3).All(corner => IsSame(
                                verticesBefore[indicesBefore[triangle + ((corner + turn) % 3)]],
                                verticesAfter[indicesAfter[i + corner]],
                                tolerance)),
                            -1);
                        if (rotation >= 0 && isFound.Add(triangle))
                        {
                            found = triangle;
                            break;
                        }
                    }
                }

                Assert.True(found >= 0, $"{partAfter.Name}'s triangle {(i - partAfter.FirstIndex) / 3} isn't one that it had: {DescribeTriangle(verticesAfter, indicesAfter, i)}");
                for (var corner = 0; corner < 3; corner++)
                {
                    corners.Add((part, (int)indicesBefore[found + ((corner + rotation) % 3)], (int)indicesAfter[i + corner]));
                }
            }
        }

        return corners;
    }

    // The animations move the bones and morph the vertices as before
    private static void ComparePoses(
        GltfModel before,
        GltfModel after,
        List<(int Part, int Before, int After)> corners)
    {
        Assert.Equal(before.Joints.Length, after.Joints.Length);
        Assert.Equal(
            before.Animations.Select(animation => (animation.Name, animation.Duration)),
            after.Animations.Select(animation => (animation.Name, animation.Duration)));
        var verticesBefore = before.VertexArrays.SelectMany(array => array).ToArray();
        var verticesAfter = after.VertexArrays.SelectMany(array => array).ToArray();
        var size = Vector3.Distance(before.BoundsMin, before.BoundsMax);
        var poses = (Before: new GltfPose(before), After: new GltfPose(after));
        var joints = (Before: new GpuModelJoint[before.Joints.Length], After: new GpuModelJoint[after.Joints.Length]);
        var offsets = (Before: new GpuModelMorphOffset[before.MorphOffsetCount], After: new GpuModelMorphOffset[after.MorphOffsetCount]);
        // At rest, and at moments through each animation
        foreach (var animation in before.Animations.Prepend(null))
        {
            var steps = animation == null ? 0 : 8;
            for (var step = 0; step <= steps; step++)
            {
                var time = animation == null ? TimeSpan.Zero : animation.Duration * step / steps;
                if (animation != null)
                {
                    Assert.True(poses.Before.TryBlend(animation.Name, time, 1, false));
                    Assert.True(poses.After.TryBlend(animation.Name, time, 1, false));
                }

                poses.Before.GetJoints(joints.Before);
                poses.After.GetJoints(joints.After);
                for (var i = 0; i < joints.Before.Length; i++)
                {
                    var (jointBefore, jointAfter) = (joints.Before[i], joints.After[i]);
                    var difference = MathF.Max(
                        Vector4.Distance(jointBefore.X, jointAfter.X),
                        MathF.Max(Vector4.Distance(jointBefore.Y, jointAfter.Y), Vector4.Distance(jointBefore.Z, jointAfter.Z)));
                    Assert.True(difference < 0.001f * MathF.Max(1, size), $"{animation?.Name} at {time}: joint {i} is {difference} from where it was");
                }

                poses.Before.GetMorphOffsets(offsets.Before);
                poses.After.GetMorphOffsets(offsets.After);
                foreach (var (part, vertexBefore, vertexAfter) in corners)
                {
                    var offsetBefore = offsets.Before[before.Parts[part].FirstMorphVertex + (int)verticesBefore[vertexBefore].MorphVertex];
                    var offsetAfter = offsets.After[after.Parts[part].FirstMorphVertex + (int)verticesAfter[vertexAfter].MorphVertex];
                    AssertClose(offsetBefore.Position, offsetAfter.Position, 1e-4f * MathF.Max(1, size));
                    AssertClose(offsetBefore.Normal, offsetAfter.Normal, NormalTolerance);
                }
            }
        }
    }

    // The first is the part's own triangles, and each after it has fewer, which are further from them, over the part's vertices
    private static void CheckLevelsOfDetail(GltfModel model, GpuModelPart part)
    {
        var levels = part.LevelsOfDetail;
        Assert.Equal(new GpuModelLevelOfDetail(part.FirstIndex, part.IndexCount, 0), levels[0]);
        var indices = model.IndexArrays.SelectMany(array => array).ToArray();
        var partVertices = indices.AsSpan(part.FirstIndex, part.IndexCount).ToArray().ToHashSet();
        for (var i = 1; i < levels.Length; i++)
        {
            var level = levels[i];
            // The simplifier can stop a little short of the triangles it's asked for, and some can take nothing away
            Assert.InRange(level.IndexCount, MeshPrimitive.MinimumLevelTriangles * 3 / 2, levels[i - 1].IndexCount * 3 / 4);
            Assert.True(level.Error >= levels[i - 1].Error, $"Level {i}'s error is {level.Error}, and level {i - 1}'s {levels[i - 1].Error}");
            Assert.All(indices.AsSpan(level.FirstIndex, level.IndexCount).ToArray(), index => Assert.Contains(index, partVertices));
        }

        Assert.InRange(levels.Length, 1, MeshPrimitive.MaximumLevels + 1);
    }

    private static bool IsSame(
        GpuModelVertex expected,
        GpuModelVertex actual,
        float tolerance)
    {
        // Texture coordinates keep 17 bits from -1 to 1, and relative to the largest beyond that
        var textureTolerance = 1e-4f * MathF.Max(1, MathF.Max(MathF.Abs(expected.TexCoord.X), MathF.Abs(expected.TexCoord.Y)));
        var weights = Vector4.Abs(ToVector(expected.Weights) - ToVector(actual.Weights));
        return Vector3.Distance(expected.Position, actual.Position) <= tolerance &&
               Vector3.Distance(expected.Normal, actual.Normal) <= NormalTolerance &&
               Vector2.Distance(expected.TexCoord, actual.TexCoord) <= textureTolerance &&
               Vector4.Distance(expected.Color, actual.Color) <= ColorTolerance &&
               expected.Joints == actual.Joints &&
               MathF.Max(MathF.Max(weights.X, weights.Y), MathF.Max(weights.Z, weights.W)) <= 2;
    }

    private static float GetLargestComponent(Vector3 vector)
    {
        var size = Vector3.Abs(vector);
        return MathF.Max(size.X, MathF.Max(size.Y, size.Z));
    }

    private static Vector4 ToVector(UShort4 value)
    {
        return new Vector4(value.X, value.Y, value.Z, value.W);
    }

    private static Vector3 GetCenter(
        GpuModelVertex[] vertices,
        uint[] indices,
        int first)
    {
        return (vertices[indices[first]].Position + vertices[indices[first + 1]].Position + vertices[indices[first + 2]].Position) / 3;
    }

    private static (int X, int Y, int Z) GetCell(Vector3 position, float cellSize)
    {
        var cell = position / cellSize;
        return ((int)MathF.Floor(cell.X), (int)MathF.Floor(cell.Y), (int)MathF.Floor(cell.Z));
    }

    private static string DescribeTriangle(
        GpuModelVertex[] vertices,
        uint[] indices,
        int first)
    {
        return string.Join("; ", Enumerable.Range(first, 3).Select(i => vertices[indices[i]]).Select(vertex => $"{vertex.Position}, {vertex.Normal}, {vertex.TexCoord}"));
    }

    private static void AssertClose(
        Vector3 expected,
        Vector3 actual,
        float tolerance)
    {
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, got {actual}");
    }

    private static string[] GetStrings(JsonObject root, string name)
    {
        return (root[name] as JsonArray ?? []).Select(item => item!.GetValue<string>()).ToArray();
    }

    private static byte[] GetImage(
        JsonObject root,
        byte[] binary,
        int image)
    {
        return Glb.GetBytes(binary, root["bufferViews"]![root["images"]![image]!["bufferView"]!.GetValue<int>()]!).ToArray();
    }

    // A ball of radius 1, of rings of quads around it from the top, with texture coordinates. Each pole is one point, which a vertex for
    // each segment shares, and the seam has a vertex on each side
    private static Ball MakeBall(int segments, int rings)
    {
        var positions = new List<Vector3>();
        var coordinates = new List<Vector2>();
        for (var ring = 0; ring <= rings; ring++)
        {
            for (var segment = 0; segment <= segments; segment++)
            {
                var latitude = MathF.PI * ring / rings;
                var longitude = 2 * MathF.PI * segment / segments;
                var isPole = ring == 0 || ring == rings;
                positions.Add(isPole
                    ? new Vector3(0, ring == 0 ? 1 : -1, 0)
                    : new Vector3(MathF.Sin(latitude) * MathF.Cos(longitude), MathF.Cos(latitude), MathF.Sin(latitude) * MathF.Sin(longitude)));
                coordinates.Add(new Vector2(isPole ? 0.5f : segment / (float)segments, ring / (float)rings));
            }
        }

        // Counterclockwise seen from outside, without those at the poles that would have no area
        var indices = new List<uint>();
        for (var ring = 0; ring < rings; ring++)
        {
            for (var segment = 0; segment < segments; segment++)
            {
                var corner = (uint)((ring * (segments + 1)) + segment);
                var below = corner + (uint)segments + 1;
                if (ring < rings - 1)
                {
                    indices.AddRange([corner, below + 1, below]);
                }

                if (ring > 0)
                {
                    indices.AddRange([corner, corner + 1, below + 1]);
                }
            }
        }

        return new Ball([.. positions], [.. coordinates], [.. indices]);
    }

    // A .glb file of a ball, its normals pointing out, with the rest of the JSON, and buffer views for it after the ball's four
    private static byte[] MakeGlb(
        Ball ball,
        string json,
        params byte[][] moreViews)
    {
        byte[][] views =
        [
            MemoryMarshal.AsBytes(ball.Positions.AsSpan()).ToArray(),
            MemoryMarshal.AsBytes(ball.Positions.AsSpan()).ToArray(),
            MemoryMarshal.AsBytes(ball.TextureCoordinates.AsSpan()).ToArray(),
            MemoryMarshal.AsBytes(ball.Indices.AsSpan()).ToArray(),
            .. moreViews
        ];
        var root = JsonNode.Parse($$"""
            {
              "asset": { "version": "2.0" },
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": {{ball.Positions.Length}}, "type": "VEC3", "min": [-1, -1, -1], "max": [1, 1, 1] },
                { "bufferView": 1, "componentType": 5126, "count": {{ball.Positions.Length}}, "type": "VEC3" },
                { "bufferView": 2, "componentType": 5126, "count": {{ball.Positions.Length}}, "type": "VEC2" },
                { "bufferView": 3, "componentType": 5125, "count": {{ball.Indices.Length}}, "type": "SCALAR" }
              ],
              "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 3 }] }],
              "nodes": [{ "mesh": 0 }]
            }
            """)!.AsObject();
        if (json.Length > 0)
        {
            foreach (var (name, value) in JsonNode.Parse($"{{{json}}}")!.AsObject().ToList())
            {
                root[name] = value!.DeepClone();
            }
        }

        var bufferViews = new JsonArray();
        using var binary = new MemoryStream();
        foreach (var view in views)
        {
            while (binary.Length % 4 != 0)
            {
                binary.WriteByte(0);
            }

            bufferViews.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = binary.Length, ["byteLength"] = view.Length });
            binary.Write(view);
        }

        root["bufferViews"] = bufferViews;
        root["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = binary.Length });
        return Glb.Write(root, binary.ToArray());
    }

    private static byte[] ChangeJson(byte[] glb, Action<JsonObject> change)
    {
        var (root, binary) = Glb.Read(glb);
        change(root);
        return Glb.Write(root, binary);
    }

    private sealed record Ball(
        Vector3[] Positions,
        Vector2[] TextureCoordinates,
        uint[] Indices);
}
