// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text.Json;

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     Reads the meshes, objects and materials of a .glb file: binary
///     <see href="https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html">glTF 2.0</see>.
/// </summary>
internal sealed class GltfReader
{
    private const uint Magic = 0x46546C67; // "glTF"
    private const uint ChunkJson = 0x4E4F534A; // "JSON"
    private const uint ChunkBinary = 0x004E4942; // "BIN\0"
    private const int ModeTriangles = 4;

    // Deeper than any real model; a file with a loop of nodes would never end
    private const int MaxNodeDepth = 256;

    // glTF's, for a mesh without a material
    private static readonly GpuModelMaterial DefaultMaterial = new(string.Empty, new Rgba32F(1, 1, 1, 1), 1, 1, Vector3.Zero, false);

    private readonly JsonElement _root;
    private readonly ReadOnlyMemory<byte> _binary;
    private readonly List<GpuModelVertex> _vertices = [];
    private readonly List<uint> _indices = [];
    private readonly List<GpuModelPart> _parts = [];
    private readonly List<GpuModelMaterial> _materials = [];
    private readonly Dictionary<(int Mesh, int Primitive, bool IsMirrored), (int First, int Count)> _ranges = [];
    private Vector3 _min = new(float.PositiveInfinity);
    private Vector3 _max = new(float.NegativeInfinity);

    private GltfReader(JsonElement root, ReadOnlyMemory<byte> binary)
    {
        _root = root;
        _binary = binary;
    }

    /// <summary>
    ///     Reads a .glb file.
    /// </summary>
    /// <exception cref="InvalidDataException">The file isn't valid, or needs something that isn't supported.</exception>
    public static GltfModel Read(ReadOnlyMemory<byte> file)
    {
        try
        {
            var (json, binary) = ReadChunks(file);
            using var document = JsonDocument.Parse(json);
            return new GltfReader(document.RootElement, binary).Read();
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException
                                              or ArgumentException or IndexOutOfRangeException or OverflowException)
        {
            // JSON of the wrong shape, or numbers that point outside of the file
            throw new InvalidDataException($"The .glb file is damaged: {exception.Message}", exception);
        }
    }

    private static (ReadOnlyMemory<byte> Json, ReadOnlyMemory<byte> Binary) ReadChunks(ReadOnlyMemory<byte> file)
    {
        if (file.Length < 12 || ReadUInt32(file, 0) != Magic)
        {
            throw new InvalidDataException("It isn't a .glb file.");
        }

        var version = ReadUInt32(file, 4);
        if (version != 2)
        {
            throw new InvalidDataException($"It's glTF {version}; only glTF 2 is supported.");
        }

        ReadOnlyMemory<byte> json = default;
        ReadOnlyMemory<byte> binary = default;
        var length = checked((int)ReadUInt32(file, 8));
        for (var offset = 12; offset + 8 <= length;)
        {
            var chunkLength = checked((int)ReadUInt32(file, offset));
            var chunkType = ReadUInt32(file, offset + 4);
            var chunk = file.Slice(offset + 8, chunkLength);
            if (chunkType == ChunkJson)
            {
                json = chunk;
            }
            else if (chunkType == ChunkBinary)
            {
                binary = chunk;
            }

            offset = checked(offset + 8 + chunkLength);
        }

        return (json, binary);
    }

    private static uint ReadUInt32(ReadOnlyMemory<byte> file, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(file.Span[offset..]);
    }

    private static float GetFloat(JsonElement element, string name, float defaultValue)
    {
        return element.TryGetProperty(name, out var value) ? value.GetSingle() : defaultValue;
    }

    private static int GetInt(JsonElement element, string name, int defaultValue)
    {
        return element.TryGetProperty(name, out var value) ? value.GetInt32() : defaultValue;
    }

    private static string GetName(JsonElement element)
    {
        return element.TryGetProperty("name", out var name) ? name.GetString()! : string.Empty;
    }

    private static float[]? GetFloats(JsonElement element, string name, int count)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        var result = value.EnumerateArray().Select(item => item.GetSingle()).ToArray();
        return result.Length == count ? result : throw new InvalidDataException($"The .glb file is damaged: {name} has {result.Length} numbers.");
    }

    private static Matrix4x4 GetTransform(JsonElement node)
    {
        // glTF's matrices are for column vectors, and stored by column; .NET's are for row vectors, and stored by row: the same order
        if (GetFloats(node, "matrix", 16) is { } m)
        {
            return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
        }

        var scale = GetFloats(node, "scale", 3) is { } s ? new Vector3(s) : Vector3.One;
        var rotation = GetFloats(node, "rotation", 4) is { } r ? new Quaternion(r[0], r[1], r[2], r[3]) : Quaternion.Identity;
        var translation = GetFloats(node, "translation", 3) is { } t ? new Vector3(t) : Vector3.Zero;
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);
    }

    private GltfModel Read()
    {
        // Such as compressed meshes: without the extension, the file can't be read correctly
        if (_root.TryGetProperty("extensionsRequired", out var extensions) && extensions.GetArrayLength() > 0)
        {
            throw new InvalidDataException($"It needs glTF extensions that aren't supported: {string.Join(", ", extensions.EnumerateArray())}.");
        }

        foreach (var material in GetItems("materials"))
        {
            _materials.Add(ReadMaterial(material));
        }

        var nodes = GetItems("nodes");
        foreach (var node in GetRootNodes(nodes))
        {
            ReadNode(nodes, node, Matrix4x4.Identity, 0);
        }

        if (_parts.Count == 0)
        {
            throw new InvalidDataException("It has no meshes.");
        }

        var ignored = ImmutableArray.CreateBuilder<string>();
        foreach (var name in new[] { "textures", "skins", "animations" })
        {
            if (GetItems(name).Length > 0)
            {
                ignored.Add(name);
            }
        }

        return new GltfModel([.. _vertices], [.. _indices], [.. _parts], _min, _max, ignored.ToImmutable());
    }

    private JsonElement[] GetItems(string name)
    {
        return _root.TryGetProperty(name, out var items) ? [.. items.EnumerateArray()] : [];
    }

    private IEnumerable<int> GetRootNodes(JsonElement[] nodes)
    {
        var scenes = GetItems("scenes");
        if (scenes.Length > 0)
        {
            var scene = scenes[GetInt(_root, "scene", 0)];
            return scene.TryGetProperty("nodes", out var items) ? [.. items.EnumerateArray().Select(item => item.GetInt32())] : [];
        }

        // Without a scene: the nodes that aren't in another
        var children = nodes
            .Where(node => node.TryGetProperty("children", out _))
            .SelectMany(node => node.GetProperty("children").EnumerateArray())
            .Select(item => item.GetInt32())
            .ToHashSet();
        return Enumerable.Range(0, nodes.Length).Where(i => !children.Contains(i));
    }

    private static GpuModelMaterial ReadMaterial(JsonElement material)
    {
        // Everything is optional, with glTF's defaults
        var surface = material.TryGetProperty("pbrMetallicRoughness", out var value) ? value : default;
        var hasSurface = surface.ValueKind == JsonValueKind.Object;
        var color = hasSurface ? GetFloats(surface, "baseColorFactor", 4) : null;
        return new GpuModelMaterial(
            GetName(material),
            color == null ? new Rgba32F(1, 1, 1, 1) : new Rgba32F(color[0], color[1], color[2], color[3]),
            hasSurface ? GetFloat(surface, "metallicFactor", 1) : 1,
            hasSurface ? GetFloat(surface, "roughnessFactor", 1) : 1,
            GetFloats(material, "emissiveFactor", 3) is { } emissive ? new Vector3(emissive) : Vector3.Zero,
            material.TryGetProperty("doubleSided", out var isDoubleSided) && isDoubleSided.GetBoolean());
    }

    private void ReadNode(JsonElement[] nodes, int index, Matrix4x4 parentTransform, int depth)
    {
        if (depth > MaxNodeDepth)
        {
            throw new InvalidDataException("The .glb file is damaged: its nodes are in a loop.");
        }

        var node = nodes[index];
        var transform = GetTransform(node) * parentTransform;
        if (node.TryGetProperty("mesh", out var mesh))
        {
            ReadMesh(GetName(node), mesh.GetInt32(), transform);
        }

        if (node.TryGetProperty("children", out var children))
        {
            foreach (var child in children.EnumerateArray())
            {
                ReadNode(nodes, child.GetInt32(), transform, depth + 1);
            }
        }
    }

    private void ReadMesh(string name, int meshIndex, Matrix4x4 transform)
    {
        // A mirrored object's faces turn around, so their indices do too. Objects with the same mesh share everything else
        var isMirrored = transform.GetDeterminant() < 0;
        var primitiveIndex = 0;
        foreach (var primitive in _root.GetProperty("meshes")[meshIndex].GetProperty("primitives").EnumerateArray())
        {
            var key = (meshIndex, primitiveIndex++, isMirrored);
            if (!_ranges.TryGetValue(key, out var range))
            {
                range = ReadPrimitive(primitive, isMirrored);
                _ranges.Add(key, range);
            }

            if (range.Count == 0)
            {
                continue;
            }

            var material = GetInt(primitive, "material", -1);
            _parts.Add(new GpuModelPart(
                name,
                material >= 0 ? _materials[material] : DefaultMaterial,
                transform,
                range.First,
                range.Count));
            for (var i = range.First; i < range.First + range.Count; i++)
            {
                var position = Vector3.Transform(_vertices[(int)_indices[i]].Position, transform);
                _min = Vector3.Min(_min, position);
                _max = Vector3.Max(_max, position);
            }
        }
    }

    private (int First, int Count) ReadPrimitive(JsonElement primitive, bool isMirrored)
    {
        var mode = GetInt(primitive, "mode", ModeTriangles);
        if (mode != ModeTriangles)
        {
            throw new InvalidDataException($"It has a mesh that isn't made of triangles (glTF mode {mode}).");
        }

        var attributes = primitive.GetProperty("attributes");
        var positions = ReadAccessor(attributes.GetProperty("POSITION").GetInt32(), out var positionSize);
        var normals = ReadAttribute(attributes, "NORMAL", out var normalSize);
        var texCoords = ReadAttribute(attributes, "TEXCOORD_0", out var texCoordSize);
        var colors = ReadAttribute(attributes, "COLOR_0", out var colorSize);
        var count = positions.Length / positionSize;
        if (positionSize != 3 ||
            (normals != null && (normalSize != 3 || normals.Length / normalSize != count)) ||
            (texCoords != null && (texCoordSize != 2 || texCoords.Length / texCoordSize != count)) ||
            (colors != null && (colorSize is not (3 or 4) || colors.Length / colorSize != count)))
        {
            throw new InvalidDataException("The .glb file is damaged: the vertices of a mesh don't fit together.");
        }

        var vertices = new GpuModelVertex[count];
        for (var i = 0; i < count; i++)
        {
            vertices[i].Position = new Vector3(positions.AsSpan(i * 3, 3));
            vertices[i].Normal = normals == null ? Vector3.Zero : new Vector3(normals.AsSpan(i * 3, 3));
            vertices[i].TexCoord = texCoords == null ? Vector2.Zero : new Vector2(texCoords.AsSpan(i * 2, 2));
            vertices[i].Color = colors == null
                ? Vector4.One
                : new Vector4(new Vector3(colors.AsSpan(i * colorSize, 3)), colorSize == 4 ? colors[(i * colorSize) + 3] : 1);
        }

        var indices = primitive.TryGetProperty("indices", out var accessor)
            ? ReadIndices(accessor.GetInt32(), count)
            : [.. Enumerable.Range(0, count)];
        if (indices.Length % 3 != 0)
        {
            throw new InvalidDataException($"The .glb file is damaged: a mesh of triangles has {indices.Length} indices.");
        }

        if (normals == null)
        {
            // Each face is flat, so faces can't share vertices
            vertices = [.. indices.Select(index => vertices[index])];
            indices = [.. Enumerable.Range(0, vertices.Length)];
            for (var i = 0; i < vertices.Length; i += 3)
            {
                var normal = Vector3.Cross(vertices[i + 1].Position - vertices[i].Position, vertices[i + 2].Position - vertices[i].Position);
                normal = normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : Vector3.UnitY;
                vertices[i].Normal = vertices[i + 1].Normal = vertices[i + 2].Normal = normal;
            }
        }

        var firstVertex = _vertices.Count;
        var firstIndex = _indices.Count;
        _vertices.AddRange(vertices);
        for (var i = 0; i < indices.Length; i += 3)
        {
            var (second, third) = isMirrored ? (i + 2, i + 1) : (i + 1, i + 2);
            _indices.Add((uint)(firstVertex + indices[i]));
            _indices.Add((uint)(firstVertex + indices[second]));
            _indices.Add((uint)(firstVertex + indices[third]));
        }

        return (firstIndex, indices.Length);
    }

    private float[]? ReadAttribute(JsonElement attributes, string name, out int size)
    {
        size = 0;
        return attributes.TryGetProperty(name, out var accessor) ? ReadAccessor(accessor.GetInt32(), out size) : null;
    }

    private int[] ReadIndices(int accessorIndex, int vertexCount)
    {
        var (accessor, data, stride, count) = GetAccessor(accessorIndex, out var componentType, out var size);
        if (size != 1 || accessor.TryGetProperty("sparse", out _))
        {
            throw new InvalidDataException("The .glb file is damaged: a mesh's indices aren't single numbers.");
        }

        var result = new int[count];
        for (var i = 0; i < count; i++)
        {
            var element = data.Span[(i * stride)..];
            var index = componentType switch
            {
                5121 => element[0],
                5123 => BinaryPrimitives.ReadUInt16LittleEndian(element),
                5125 => BinaryPrimitives.ReadUInt32LittleEndian(element),
                _ => throw new InvalidDataException($"The .glb file is damaged: indices of type {componentType}.")
            };
            // Checked here, because the GPU doesn't
            result[i] = index < vertexCount ? (int)index : throw new InvalidDataException($"The .glb file is damaged: vertex {index} of {vertexCount}.");
        }

        return result;
    }

    private float[] ReadAccessor(int accessorIndex, out int size)
    {
        var (accessor, data, stride, count) = GetAccessor(accessorIndex, out var componentType, out size);
        var isNormalized = accessor.TryGetProperty("normalized", out var normalized) && normalized.GetBoolean();
        var componentSize = GetComponentSize(componentType);
        var result = new float[checked(count * size)];
        for (var i = 0; i < count; i++)
        {
            for (var j = 0; j < size; j++)
            {
                var component = data.Span[((i * stride) + (j * componentSize))..];
                result[(i * size) + j] = (componentType, isNormalized) switch
                {
                    (5126, _) => BinaryPrimitives.ReadSingleLittleEndian(component),
                    (5121, true) => component[0] / 255f,
                    (5123, true) => BinaryPrimitives.ReadUInt16LittleEndian(component) / 65535f,
                    _ => throw new InvalidDataException($"It has vertices with numbers of a type that isn't supported (glTF component type {componentType}).")
                };
            }
        }

        return result;
    }

    private (JsonElement Accessor, ReadOnlyMemory<byte> Data, int Stride, int Count) GetAccessor(int index, out int componentType, out int size)
    {
        var accessor = _root.GetProperty("accessors")[index];
        componentType = accessor.GetProperty("componentType").GetInt32();
        size = accessor.GetProperty("type").GetString() switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            var type => throw new InvalidDataException($"The .glb file is damaged: a mesh has data of type {type}.")
        };
        if (accessor.TryGetProperty("sparse", out _) || !accessor.TryGetProperty("bufferView", out var viewIndex))
        {
            throw new InvalidDataException("It has sparse data, which isn't supported.");
        }

        var count = accessor.GetProperty("count").GetInt32();
        var view = _root.GetProperty("bufferViews")[viewIndex.GetInt32()];
        var buffer = view.GetProperty("buffer").GetInt32();
        if (buffer != 0 || _root.GetProperty("buffers")[0].TryGetProperty("uri", out _))
        {
            throw new InvalidDataException("It has data in other files, which isn't supported.");
        }

        var elementSize = GetComponentSize(componentType) * size;
        var stride = GetInt(view, "byteStride", elementSize);
        var data = _binary.Slice(GetInt(view, "byteOffset", 0), view.GetProperty("byteLength").GetInt32())[GetInt(accessor, "byteOffset", 0)..];
        if (count < 1 || stride < elementSize || ((long)(count - 1) * stride) + elementSize > data.Length)
        {
            throw new InvalidDataException("The .glb file is damaged: a mesh's data is outside of the file.");
        }

        return (accessor, data, stride, count);
    }

    private static int GetComponentSize(int componentType)
    {
        return componentType switch
        {
            5120 or 5121 => 1,
            5122 or 5123 => 2,
            5125 or 5126 => 4,
            _ => throw new InvalidDataException($"The .glb file is damaged: numbers of type {componentType}.")
        };
    }
}
