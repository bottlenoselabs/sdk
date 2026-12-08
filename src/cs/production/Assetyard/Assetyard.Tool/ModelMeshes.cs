// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Optimizes the meshes of a cooked model, a .glb file (binary glTF), with meshoptimizer. Each primitive of triangles, see
///     <see cref="MeshPrimitive" />, has its vertices merged and ordered for the GPU, and levels of detail, in the extension
///     <see cref="LevelsOfDetailExtension" />. Then the data of every accessor, animations' too, is compressed with the extension
///     KHR_meshopt_compression, and normals and tangents become integers, with KHR_mesh_quantization, so a loader needs those
///     extensions. Images stay as they are. Runs after <see cref="ModelTextures" />, which moves buffer views.
/// </summary>
internal static class ModelMeshes
{
    /// <summary>
    ///     The extension of primitives that have levels of detail: <c>{"levels": [{"indices": accessor, "error": distance}, ...]}</c>,
    ///     from the finest to the coarsest. The error is how far the level's triangles are from the primitive's, at most, in the units of
    ///     the mesh. Each level uses the primitive's vertices. The primitive is level 0, so a loader without the extension can ignore it.
    /// </summary>
    public const string LevelsOfDetailExtension = "DNAENGINE_lod";

    /// <summary>
    ///     The extension that compresses buffer views.
    /// </summary>
    public const string CompressionExtension = "KHR_meshopt_compression";

    /// <summary>
    ///     The extension that allows integers for normals and tangents.
    /// </summary>
    public const string QuantizationExtension = "KHR_mesh_quantization";

    // A primitive's mode that's a list of triangles; also glTF's default
    private const int TrianglesMode = 4;

    // The extensions with buffer views that only they know of, which can't be moved, or that compress meshes themselves
    private static readonly string[] OwnBufferViewExtensions = ["KHR_draco_mesh_compression", "EXT_meshopt_compression", CompressionExtension];

    // What an accessor is used for, which says how to compress it, when it isn't an attribute of a primitive that's optimized
    private enum AccessorUse
    {
        Other,
        Vertices,
        Triangles,
        Indices,
        Rotations,
        Vectors
    }

    /// <summary>
    ///     Optimizes the meshes of a model.
    /// </summary>
    /// <param name="glb">The model.</param>
    /// <param name="warnings">Where to add what could be better, each line indented by two spaces.</param>
    /// <param name="error">Why it failed, each line indented by two spaces; or null.</param>
    /// <returns>The model with its meshes optimized; the same when it has none; or null when it failed.</returns>
    public static byte[]? Optimize(
        byte[] glb,
        List<string> warnings,
        out string? error)
    {
        error = null;
        try
        {
            var (root, binary) = Glb.Read(glb);
            return Optimize(glb, root, binary, warnings);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException)
        {
            error = $"  The model's meshes can't be optimized: {exception.Message}";
            return null;
        }
        catch (AggregateException exception)
        {
            error = $"  The model's meshes can't be optimized: {string.Join("; ", exception.Flatten().InnerExceptions.Select(inner => inner.Message))}";
            return null;
        }
    }

    private static byte[] Optimize(
        byte[] glb,
        JsonObject root,
        byte[] binary,
        List<string> warnings)
    {
        if (root["accessors"] is not JsonArray { Count: > 0 } accessors)
        {
            return glb;
        }

        // Such as a model that's optimized already, whose compressed data has a buffer of its own
        if (OwnBufferViewExtensions.FirstOrDefault(extension => Glb.UsesExtension(root, extension)) is { } otherExtension)
        {
            warnings.Add($"  Its meshes aren't optimized: it uses {otherExtension}");
            return glb;
        }

        if (!Glb.IsOneBuffer(root))
        {
            warnings.Add("  Its meshes aren't optimized: its data isn't all in the .glb file");
            return glb;
        }

        if (!MeshOptimizer.IsLoaded)
        {
            warnings.Add("  Its meshes aren't optimized: that needs meshoptimizer");
            return glb;
        }

        var bufferViews = root["bufferViews"] as JsonArray ?? [];
        var accessorCount = accessors.Count;
        var references = CountReferences(root, accessorCount);
        var primitives = FindPrimitives(root, accessors, bufferViews, binary, references);

        // The JSON was read above: it can't be read from several threads at once
        var optimized = new OptimizedPrimitive[primitives.Count];
        Parallel.For(0, primitives.Count, i => optimized[i] = primitives[i].Primitive.Optimize());

        // By accessor: the primitives' first, then the rest. Accessors keep their indices, so what points to them still does
        var encoded = new List<EncodedAccessor?>(new EncodedAccessor?[accessorCount]);
        var isQuantized = false;
        var hasLevels = false;
        for (var i = 0; i < primitives.Count; i++)
        {
            var (node, _) = primitives[i];
            var result = optimized[i];
            foreach (var (accessor, attribute) in result.Attributes)
            {
                encoded[accessor] = attribute;
            }

            if (node["indices"]?.GetValue<int>() is { } indices)
            {
                encoded[indices] = result.Indices;
            }
            else
            {
                node["indices"] = AddAccessor(accessors, encoded, result.Indices);
            }

            if (result.LevelsOfDetail.Count > 0)
            {
                AddLevelsOfDetail(node, accessors, encoded, result.LevelsOfDetail);
                hasLevels = true;
            }

            isQuantized |= result.IsQuantized;
        }

        var uses = GetUses(root, accessorCount);
        for (var i = 0; i < accessorCount; i++)
        {
            // Without a buffer view, all its elements are zeros, which take no bytes already
            if (encoded[i] == null && accessors[i] is JsonObject accessor && (accessor["bufferView"] != null || accessor["sparse"] != null))
            {
                encoded[i] = EncodeOther(accessor, uses[i], bufferViews, binary);
            }
        }

        var (newBinary, fallbackLength) = WriteBufferViews(root, bufferViews, binary, accessors, encoded);
        var buffers = root["buffers"]!.AsArray();
        buffers[0]!["byteLength"] = newBinary.Length;
        if (fallbackLength > 0)
        {
            // Where the compressed buffer views would be decompressed to: it has no bytes, so a loader needs the extension
            buffers.Add(new JsonObject
            {
                ["byteLength"] = fallbackLength,
                ["extensions"] = new JsonObject { [CompressionExtension] = new JsonObject { ["fallback"] = true } }
            });
            Glb.AddExtension(root, CompressionExtension, isRequired: true);
        }

        if (isQuantized)
        {
            Glb.AddExtension(root, QuantizationExtension, isRequired: true);
        }

        if (hasLevels)
        {
            Glb.AddExtension(root, LevelsOfDetailExtension, isRequired: false);
        }

        return Glb.Write(root, newBinary);
    }

    // How many times each accessor is pointed to, by what Assetyard knows of
    private static int[] CountReferences(JsonObject root, int accessorCount)
    {
        var references = new int[accessorCount];
        foreach (var index in GetPrimitives(root).SelectMany(item => GetPrimitiveAccessors(item.Primitive)).Select(item => item.Accessor))
        {
            Count(index);
        }

        foreach (var skin in (root["skins"] as JsonArray ?? []).OfType<JsonObject>())
        {
            Count(skin["inverseBindMatrices"]?.GetValue<int>());
        }

        foreach (var sampler in GetAnimationSamplers(root))
        {
            Count(sampler["input"]?.GetValue<int>());
            Count(sampler["output"]?.GetValue<int>());
        }

        foreach (var node in (root["nodes"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (node["extensions"]?["EXT_mesh_gpu_instancing"]?["attributes"] is JsonObject attributes)
            {
                foreach (var (_, value) in attributes)
                {
                    Count(value?.GetValue<int>());
                }
            }
        }

        return references;

        void Count(int? index)
        {
            if (index is { } value && value >= 0 && value < accessorCount)
            {
                references[value]++;
            }
        }
    }

    // The primitives of triangles that can be optimized: those whose accessors are their own and fit together. Others are only compressed
    private static List<(JsonObject Node, MeshPrimitive Primitive)> FindPrimitives(
        JsonObject root,
        JsonArray accessors,
        JsonArray bufferViews,
        byte[] binary,
        int[] references)
    {
        var primitives = new List<(JsonObject Node, MeshPrimitive Primitive)>();
        foreach (var (node, mesh) in GetPrimitives(root))
        {
            var primitiveAccessors = GetPrimitiveAccessors(node).ToList();
            var isOwn = primitiveAccessors.All(item => item.Accessor >= 0 && item.Accessor < accessors.Count && references[item.Accessor] == 1 && accessors[item.Accessor] is JsonObject);
            if ((node["mode"]?.GetValue<int>() ?? TrianglesMode) != TrianglesMode || node["attributes"]?["POSITION"] == null || !isOwn)
            {
                continue;
            }

            var streams = new List<VertexStream>();
            uint[]? indices = null;
            foreach (var (accessorIndex, target, semantic) in primitiveAccessors)
            {
                var accessor = accessors[accessorIndex]!;
                var elements = GltfAccessors.Read(accessor, bufferViews, binary);
                var componentType = GltfAccessors.GetComponentType(accessor);
                if (semantic == null)
                {
                    indices = GltfAccessors.ToIndices(elements, componentType);
                }
                else
                {
                    streams.Add(new VertexStream(accessorIndex, target, semantic, componentType, GltfAccessors.GetAccessorType(accessor), GltfAccessors.IsNormalized(accessor), elements));
                }
            }

            var vertexCount = GltfAccessors.GetCount(accessors[node["attributes"]!["POSITION"]!.GetValue<int>()]!);
            indices ??= Enumerable.Range(0, vertexCount).Select(index => (uint)index).ToArray();
            if (!CanOptimize(streams, indices, vertexCount))
            {
                continue;
            }

            var primitive = new MeshPrimitive
            {
                Streams = streams,
                Indices = indices,
                VertexCount = vertexCount,
                LocksBorder = mesh["primitives"]!.AsArray().Count > 1
            };
            primitives.Add((node, primitive));
        }

        return primitives;
    }

    // Whether the primitive is what glTF says it should be: its positions are numbers, and its attributes and triangles fit together.
    // When not, it's only compressed, as it is
    private static bool CanOptimize(
        List<VertexStream> streams,
        uint[] indices,
        int vertexCount)
    {
        var hasPositions = streams
            .Where(stream => stream.Semantic == "POSITION")
            .All(stream => stream is { ComponentType: GltfAccessors.Float, IsNormalized: false, Type: "VEC3" } && stream.ToFloats().All(float.IsFinite));
        var hasVertices = streams.All(stream => stream.Elements.Length == vertexCount * stream.ElementSize && !stream.Type.StartsWith("MAT", StringComparison.Ordinal));
        var hasTriangles = indices.Length > 0 && indices.Length % 3 == 0 && indices.All(index => index < vertexCount);
        return hasPositions && hasVertices && hasTriangles;
    }

    // What each accessor is used for, when it isn't an attribute of a primitive that's optimized. An accessor used for two things is
    // compressed as it is
    private static AccessorUse[] GetUses(JsonObject root, int accessorCount)
    {
        var uses = new AccessorUse?[accessorCount];
        foreach (var (primitive, _) in GetPrimitives(root))
        {
            var isTriangles = (primitive["mode"]?.GetValue<int>() ?? TrianglesMode) == TrianglesMode;
            foreach (var (accessor, _, semantic) in GetPrimitiveAccessors(primitive))
            {
                Use(accessor, semantic != null ? AccessorUse.Vertices : isTriangles ? AccessorUse.Triangles : AccessorUse.Indices);
            }
        }

        foreach (var animation in (root["animations"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var samplers = animation["samplers"] as JsonArray ?? [];
            foreach (var channel in (animation["channels"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (channel["sampler"]?.GetValue<int>() is not { } samplerIndex || samplerIndex < 0 || samplerIndex >= samplers.Count ||
                    samplers[samplerIndex]?["output"]?.GetValue<int>() is not { } output)
                {
                    continue;
                }

                // A cubic spline's tangents aren't unit quaternions, which the filter of rotations needs
                var interpolation = samplers[samplerIndex]!["interpolation"]?.GetValue<string>() ?? "LINEAR";
                Use(output, channel["target"]?["path"]?.GetValue<string>() switch
                {
                    "rotation" when interpolation != "CUBICSPLINE" => AccessorUse.Rotations,
                    "translation" or "scale" => AccessorUse.Vectors,
                    _ => AccessorUse.Other
                });
            }
        }

        return uses.Select(use => use ?? AccessorUse.Other).ToArray();

        void Use(int index, AccessorUse use)
        {
            if (index >= 0 && index < accessorCount)
            {
                uses[index] = uses[index] == null || uses[index] == use ? use : AccessorUse.Other;
            }
        }
    }

    // An accessor that isn't an attribute of a primitive that's optimized: rotations and other vectors of animations with filters, and
    // the rest as it is
    private static EncodedAccessor EncodeOther(
        JsonObject accessor,
        AccessorUse use,
        JsonArray bufferViews,
        byte[] binary)
    {
        var elements = GltfAccessors.Read(accessor, bufferViews, binary);
        var count = GltfAccessors.GetCount(accessor);
        var componentType = GltfAccessors.GetComponentType(accessor);
        var type = GltfAccessors.GetAccessorType(accessor);
        var isNormalized = GltfAccessors.IsNormalized(accessor);
        var isFloat = componentType == GltfAccessors.Float && !isNormalized;
        if (use == AccessorUse.Rotations && isFloat && type == "VEC4")
        {
            var quaternions = GltfAccessors.ToFloats(elements, componentType, isNormalized);
            if (quaternions.All(float.IsFinite))
            {
                return MeshEncoding.EncodeQuaternions(quaternions, count);
            }
        }

        if (use == AccessorUse.Vectors && isFloat && type == "VEC3")
        {
            var vectors = GltfAccessors.ToFloats(elements, componentType, isNormalized);
            if (vectors.All(float.IsFinite))
            {
                return MeshEncoding.EncodeExponential(vectors, count, type, MeshEncoding.VectorBits, MeshOptimizer.ExponentMode.SharedVector, isVertex: false, hasBounds: false);
            }
        }

        if (use is AccessorUse.Triangles or AccessorUse.Indices)
        {
            var indices = GltfAccessors.ToIndices(elements, componentType);
            var vertexCount = (int)Math.Min(indices.Max() + 1L, int.MaxValue);
            return use == AccessorUse.Triangles && count % 3 == 0
                ? MeshEncoding.EncodeTriangles(indices, vertexCount)
                : MeshEncoding.EncodeIndexSequence(indices, vertexCount);
        }

        return MeshEncoding.EncodeUnchanged(elements, count, componentType, type, isNormalized, isVertex: use == AccessorUse.Vertices, keepsBounds: true);
    }

    private static int AddAccessor(
        JsonArray accessors,
        List<EncodedAccessor?> encoded,
        EncodedAccessor accessor)
    {
        accessors.Add(new JsonObject());
        encoded.Add(accessor);
        return accessors.Count - 1;
    }

    private static void AddLevelsOfDetail(
        JsonObject primitive,
        JsonArray accessors,
        List<EncodedAccessor?> encoded,
        IReadOnlyList<(EncodedAccessor Indices, float Error)> levelsOfDetail)
    {
        var levels = new JsonArray();
        foreach (var (indices, error) in levelsOfDetail)
        {
            levels.Add(new JsonObject { ["indices"] = AddAccessor(accessors, encoded, indices), ["error"] = error });
        }

        if (primitive["extensions"] is not JsonObject extensions)
        {
            extensions = [];
            primitive["extensions"] = extensions;
        }

        extensions[LevelsOfDetailExtension] = new JsonObject { ["levels"] = levels };
    }

    // The binary chunk again, with a buffer view for each image and each accessor, each at a multiple of 4 bytes: the images as they
    // are, and the accessors compressed. A compressed view also points to the fallback buffer, buffer 1, which has no bytes, where a
    // loader decompresses it to. Returns the binary chunk and the length of the fallback buffer
    private static (byte[] Binary, int FallbackLength) WriteBufferViews(
        JsonObject root,
        JsonArray bufferViews,
        byte[] binary,
        JsonArray accessors,
        List<EncodedAccessor?> encoded)
    {
        using var stream = new MemoryStream();
        var views = new JsonArray();
        var imageViews = new Dictionary<int, int>();
        foreach (var image in (root["images"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (image["bufferView"]?.GetValue<int>() is not { } oldView)
            {
                continue;
            }

            if (!imageViews.TryGetValue(oldView, out var newView))
            {
                var bytes = Glb.GetBytes(binary, bufferViews[oldView] ?? throw new FormatException($"there's no buffer view {oldView}"));
                newView = views.Count;
                views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = Append(stream, bytes), ["byteLength"] = bytes.Length });
                imageViews[oldView] = newView;
            }

            image["bufferView"] = newView;
        }

        var fallbackLength = 0;
        for (var i = 0; i < encoded.Count; i++)
        {
            if (encoded[i] is not { } accessor)
            {
                continue;
            }

            var length = accessor.Count * accessor.Stride;
            var view = new JsonObject();
            JsonObject? compression = null;
            if (accessor.Compressed != null)
            {
                var fallbackOffset = Glb.PadToFour(fallbackLength);
                fallbackLength = fallbackOffset + length;
                view["buffer"] = 1;
                view["byteOffset"] = fallbackOffset;
                compression = new JsonObject
                {
                    ["buffer"] = 0,
                    ["byteOffset"] = Append(stream, accessor.Compressed),
                    ["byteLength"] = accessor.Compressed.Length,
                    ["byteStride"] = accessor.Stride,
                    ["count"] = accessor.Count,
                    ["mode"] = accessor.Mode
                };
                if (accessor.Filter != MeshEncoding.NoFilter)
                {
                    compression["filter"] = accessor.Filter;
                }
            }
            else
            {
                view["buffer"] = 0;
                view["byteOffset"] = Append(stream, accessor.Elements!);
            }

            view["byteLength"] = length;
            if (accessor.Target == MeshEncoding.VertexTarget)
            {
                view["byteStride"] = accessor.Stride;
            }

            if (accessor.Target is { } target)
            {
                view["target"] = target;
            }

            if (compression != null)
            {
                view["extensions"] = new JsonObject { [CompressionExtension] = compression };
            }

            UpdateAccessor(accessors[i]!.AsObject(), accessor, views.Count);
            views.Add(view);
        }

        root["bufferViews"] = views;
        return (stream.ToArray(), fallbackLength);
    }

    private static void UpdateAccessor(
        JsonObject accessor,
        EncodedAccessor encoded,
        int view)
    {
        accessor["bufferView"] = view;
        accessor.Remove("byteOffset");
        accessor.Remove("sparse");
        accessor["componentType"] = encoded.ComponentType;
        if (encoded.IsNormalized)
        {
            accessor["normalized"] = true;
        }
        else
        {
            accessor.Remove("normalized");
        }

        accessor["count"] = encoded.Count;
        accessor["type"] = encoded.Type;
        if (!encoded.KeepsBounds)
        {
            SetBounds(accessor, "min", encoded.Minimum);
            SetBounds(accessor, "max", encoded.Maximum);
        }
    }

    private static void SetBounds(
        JsonObject accessor,
        string name,
        float[]? values)
    {
        if (values == null)
        {
            accessor.Remove(name);
        }
        else
        {
            accessor[name] = new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray());
        }
    }

    // Writes bytes at the next multiple of 4, and returns where
    private static int Append(MemoryStream stream, ReadOnlySpan<byte> bytes)
    {
        while (stream.Length % 4 != 0)
        {
            stream.WriteByte(0);
        }

        var offset = (int)stream.Length;
        stream.Write(bytes);
        return offset;
    }

    private static IEnumerable<(JsonObject Primitive, JsonObject Mesh)> GetPrimitives(JsonObject root)
    {
        foreach (var mesh in (root["meshes"] as JsonArray ?? []).OfType<JsonObject>())
        {
            foreach (var primitive in (mesh["primitives"] as JsonArray ?? []).OfType<JsonObject>())
            {
                yield return (primitive, mesh);
            }
        }
    }

    // A primitive's accessors: its attributes, its morph targets' (Target from 0), and its indices (Semantic null)
    private static IEnumerable<(int Accessor, int Target, string? Semantic)> GetPrimitiveAccessors(JsonObject primitive)
    {
        foreach (var (semantic, accessor) in primitive["attributes"] as JsonObject ?? [])
        {
            yield return (accessor?.GetValue<int>() ?? -1, -1, semantic);
        }

        var targets = primitive["targets"] as JsonArray ?? [];
        for (var target = 0; target < targets.Count; target++)
        {
            foreach (var (semantic, accessor) in targets[target] as JsonObject ?? [])
            {
                yield return (accessor?.GetValue<int>() ?? -1, target, semantic);
            }
        }

        if (primitive["indices"]?.GetValue<int>() is { } indices)
        {
            yield return (indices, -1, null);
        }
    }

    private static IEnumerable<JsonObject> GetAnimationSamplers(JsonObject root)
    {
        return (root["animations"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .SelectMany(animation => (animation["samplers"] as JsonArray ?? []).OfType<JsonObject>());
    }
}
