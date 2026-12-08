// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text.Json;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Reads the meshes, objects, materials, textures, skeletons, morph targets and animations of a .glb file: binary
///     <see href="https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html">glTF 2.0</see>.
/// </summary>
internal sealed class GltfReader
{
    private const uint Magic = 0x46546C67; // "glTF"
    private const uint ChunkJson = 0x4E4F534A; // "JSON"
    private const uint ChunkBinary = 0x004E4942; // "BIN\0"
    private const int ModeTriangles = 4;

    /// <summary>
    ///     The extension of textures whose images Assetyard compressed, and those images' media type: <c>TextureFile.GltfExtension</c> and
    ///     <c>TextureFile.GltfMediaType</c> in DNA Engine, which only has them internally.
    /// </summary>
    public const string CookedTextureExtension = "DNAENGINE_texture";

    public const string CookedTextureMediaType = "image/vnd.dnaengine.texture";

    /// <summary>
    ///     The extension of primitives with levels of detail, which Assetyard makes: <c>ModelMeshes.LevelsOfDetailExtension</c>.
    /// </summary>
    public const string LevelsOfDetailExtension = "DNAENGINE_lod";

    // The extensions that a file can need: Assetyard's compressed textures, and its compressed meshes
    private static readonly HashSet<string> SupportedRequiredExtensions =
        [CookedTextureExtension, MeshDecoder.Extension, MeshDecoder.OlderExtension, "KHR_mesh_quantization"];

    /// <summary>
    ///     How to read a texture that doesn't say: smooth and repeating.
    /// </summary>
    public static readonly GltfSampler DefaultSampler = new(
        GpuSamplerFilterMode.Linear,
        GpuSamplerFilterMode.Linear,
        GpuSamplerMipmapMode.Linear,
        true,
        GpuSamplerAddressMode.Repeat,
        GpuSamplerAddressMode.Repeat);

    private readonly JsonElement _root;
    private readonly ReadOnlyMemory<byte> _binary;
    private readonly List<GpuModelVertex[]> _vertices = [];
    private readonly List<uint[]> _indices = [];
    private readonly List<GpuModelPart> _parts = [];
    private readonly List<GpuModelMaterial> _materials = [];
    private readonly List<GltfImage> _images = [];
    private readonly Dictionary<int, int> _imageIndices = [];
    private GpuModelMaterial? _defaultMaterial;
    private readonly Dictionary<(int Mesh, int Primitive, bool IsMirrored, int JointCount), MeshRange> _ranges = [];
    private readonly Dictionary<(int Skin, int Node), int> _firstJoints = [];
    private readonly Dictionary<int, ReadOnlyMemory<byte>> _decompressedViews = [];
    private readonly List<GltfJoint> _joints = [];
    private readonly List<GltfMorph> _morphs = [];
    private readonly HashSet<string> _ignored = [];
    private int _vertexCount;
    private int _indexCount;
    private GltfNode[] _nodes = [];
    private int[] _nodeOrder = [];
    private Matrix4x4[] _matrices = [];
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

    private static float GetFloat(
        JsonElement element,
        string name,
        float defaultValue)
    {
        return element.TryGetProperty(name, out var value) ? value.GetSingle() : defaultValue;
    }

    private static int GetInt(
        JsonElement element,
        string name,
        int defaultValue)
    {
        return element.TryGetProperty(name, out var value) ? value.GetInt32() : defaultValue;
    }

    private static string GetName(JsonElement element)
    {
        return element.TryGetProperty("name", out var name) ? name.GetString()! : string.Empty;
    }

    private static float[]? GetFloats(
        JsonElement element,
        string name,
        int count)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        var result = value.EnumerateArray().Select(item => item.GetSingle()).ToArray();
        return result.Length == count ? result : throw new InvalidDataException($"The .glb file is damaged: {name} has {result.Length} numbers.");
    }

    private GltfNode ReadNode(JsonElement node, int parent)
    {
        var (weights, names) = ReadMorphWeights(node);
        var scale = GetFloats(node, "scale", 3) is { } s ? new Vector3(s) : Vector3.One;
        var rotation = GetFloats(node, "rotation", 4) is { } r ? new Quaternion(r[0], r[1], r[2], r[3]) : Quaternion.Identity;
        var translation = GetFloats(node, "translation", 3) is { } t ? new Vector3(t) : Vector3.Zero;
        return new GltfNode(
            parent,
            new GltfTransform(translation, rotation, scale),
            GetFloats(node, "matrix", 16) is { } matrix ? GetMatrix(matrix) : null,
            weights,
            names);
    }

    private (ImmutableArray<float> Weights, ImmutableArray<string> Names) ReadMorphWeights(JsonElement node)
    {
        if (!node.TryGetProperty("mesh", out var index))
        {
            return ([], []);
        }

        var mesh = _root.GetProperty("meshes")[index.GetInt32()];
        var primitives = mesh.GetProperty("primitives");
        var count = primitives.GetArrayLength() > 0 && primitives[0].TryGetProperty("targets", out var targets) ? targets.GetArrayLength() : 0;
        if (count == 0)
        {
            return ([], []);
        }

        // The names aren't in the glTF standard, but most tools write them here
        var weights = GetFloats(node, "weights", count) ?? GetFloats(mesh, "weights", count) ?? new float[count];
        ImmutableArray<string> names = mesh.TryGetProperty("extras", out var extras) && extras.ValueKind == JsonValueKind.Object &&
                                       extras.TryGetProperty("targetNames", out var items) && items.GetArrayLength() == count
            ? [.. items.EnumerateArray().Select(item => item.GetString() ?? string.Empty)]
            : [];
        return ([.. weights], names);
    }

    private static Matrix4x4 GetMatrix(ReadOnlySpan<float> m)
    {
        // glTF's matrices are for column vectors, and stored by column; .NET's are for row vectors, and stored by row: the same order
        return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
    }

    private GltfModel Read()
    {
        // Such as compressed meshes: without the extension, the file can't be read correctly
        var unsupported = _root.TryGetProperty("extensionsRequired", out var extensions)
            ? extensions.EnumerateArray().Select(extension => extension.ToString()).Where(extension => !SupportedRequiredExtensions.Contains(extension)).ToList()
            : [];
        if (unsupported.Count > 0)
        {
            throw new InvalidDataException($"It needs glTF extensions that aren't supported: {string.Join(", ", unsupported)}.");
        }

        foreach (var material in GetItems("materials"))
        {
            _materials.Add(ReadMaterial(material));
        }

        var nodes = GetItems("nodes");
        ReadNodes(nodes);
        foreach (var node in GetNodesInScene(nodes))
        {
            if (nodes[node].TryGetProperty("mesh", out var mesh))
            {
                ReadMesh(GetName(nodes[node]), mesh.GetInt32(), node, GetInt(nodes[node], "skin", -1));
            }
        }

        if (_parts.Count == 0)
        {
            throw new InvalidDataException("It has no meshes.");
        }

        var animations = GetItems("animations").Select(ReadAnimation).ToImmutableArray();
        return new GltfModel(
            [.. _vertices],
            [.. _indices],
            [.. _parts],
            _min,
            _max,
            _defaultMaterial == null ? [.. _materials] : [.. _materials, _defaultMaterial],
            [.. _images],
            _nodes,
            _nodeOrder,
            [.. _joints],
            [.. _morphs],
            animations,
            [.. _ignored.Order(StringComparer.Ordinal)]);
    }

    private JsonElement[] GetItems(string name)
    {
        return _root.TryGetProperty(name, out var items) ? [.. items.EnumerateArray()] : [];
    }

    private static IEnumerable<int> GetChildren(JsonElement node)
    {
        return node.TryGetProperty("children", out var children) ? children.EnumerateArray().Select(child => child.GetInt32()) : [];
    }

    private void ReadNodes(JsonElement[] nodes)
    {
        var parents = new int[nodes.Length];
        Array.Fill(parents, -1);
        for (var i = 0; i < nodes.Length; i++)
        {
            foreach (var child in GetChildren(nodes[i]))
            {
                parents[child] = parents[child] < 0 ? i : throw new InvalidDataException("The .glb file is damaged: a node has several parents.");
            }
        }

        // From the nodes without a parent to their children, and so on. Nodes in a loop all have a parent, so they're never reached
        var order = Enumerable.Range(0, nodes.Length).Where(i => parents[i] < 0).ToList();
        for (var i = 0; i < order.Count; i++)
        {
            order.AddRange(GetChildren(nodes[order[i]]));
        }

        if (order.Count != nodes.Length)
        {
            throw new InvalidDataException("The .glb file is damaged: its nodes are in a loop.");
        }

        _nodes = [.. nodes.Select((node, i) => ReadNode(node, parents[i]))];
        _nodeOrder = [.. order];
        _matrices = new Matrix4x4[nodes.Length];
        GltfPose.GetMatrices(_nodes, _nodeOrder, [.. _nodes.Select(node => node.Rest)], _matrices);
    }

    private IEnumerable<int> GetNodesInScene(JsonElement[] nodes)
    {
        var scenes = GetItems("scenes");
        if (scenes.Length == 0)
        {
            return _nodeOrder;
        }

        var scene = scenes[GetInt(_root, "scene", 0)];
        var isInScene = new bool[nodes.Length];
        if (scene.TryGetProperty("nodes", out var roots))
        {
            foreach (var root in roots.EnumerateArray())
            {
                isInScene[root.GetInt32()] = true;
            }
        }

        foreach (var i in _nodeOrder)
        {
            isInScene[i] |= _nodes[i].Parent >= 0 && isInScene[_nodes[i].Parent];
        }

        return _nodeOrder.Where(i => isInScene[i]);
    }

    private GpuModelMaterial ReadMaterial(JsonElement material)
    {
        // Everything is optional, with glTF's defaults
        var surface = material.TryGetProperty("pbrMetallicRoughness", out var value) ? value : default;
        var hasSurface = surface.ValueKind == JsonValueKind.Object;
        var color = hasSurface ? GetFloats(surface, "baseColorFactor", 4) : null;
        var alphaMode = material.TryGetProperty("alphaMode", out var mode) ? mode.GetString() : "OPAQUE";
        return new GpuModelMaterial
        {
            Name = GetName(material),
            BaseColor = color == null ? new Rgba32F(1, 1, 1, 1) : new Rgba32F(color[0], color[1], color[2], color[3]),
            Metallic = hasSurface ? GetFloat(surface, "metallicFactor", 1) : 1,
            Roughness = hasSurface ? GetFloat(surface, "roughnessFactor", 1) : 1,
            Emissive = GetFloats(material, "emissiveFactor", 3) is { } emissive ? new Vector3(emissive) : Vector3.Zero,
            NormalScale = material.TryGetProperty("normalTexture", out var normal) ? GetFloat(normal, "scale", 1) : 1,
            OcclusionStrength = material.TryGetProperty("occlusionTexture", out var occlusion) ? GetFloat(occlusion, "strength", 1) : 1,
            AlphaMode = alphaMode switch
            {
                "OPAQUE" => GpuModelAlphaMode.Opaque,
                "MASK" => GpuModelAlphaMode.Mask,
                "BLEND" => GpuModelAlphaMode.Blend,
                _ => throw new InvalidDataException($"The .glb file is damaged: a material has the alpha mode {alphaMode}.")
            },
            AlphaCutoff = GetFloat(material, "alphaCutoff", 0.5f),
            IsDoubleSided = material.TryGetProperty("doubleSided", out var isDoubleSided) && isDoubleSided.GetBoolean(),
            Sources = new GltfMaterialTextures(
                hasSurface ? ReadTexture(surface, "baseColorTexture") : null,
                hasSurface ? ReadTexture(surface, "metallicRoughnessTexture") : null,
                ReadTexture(material, "emissiveTexture"),
                ReadTexture(material, "normalTexture"),
                ReadTexture(material, "occlusionTexture"))
        };
    }

    private GltfTexture? ReadTexture(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var use))
        {
            return null;
        }

        if (GetInt(use, "texCoord", 0) != 0)
        {
            _ignored.Add("textures with a second UV map");
            return null;
        }

        if (use.TryGetProperty("extensions", out var extensions) && extensions.TryGetProperty("KHR_texture_transform", out _))
        {
            // Without it, the texture would be in the wrong place or of the wrong size
            _ignored.Add("textures that are moved or scaled by their material");
            return null;
        }

        var texture = _root.GetProperty("textures")[use.GetProperty("index").GetInt32()];
        if (GetSource(texture) is not { } source)
        {
            // The image is in another extension, such as for WebP
            _ignored.Add("textures that aren't PNG or JPEG");
            return null;
        }

        var sampler = texture.TryGetProperty("sampler", out var index) ? ReadSampler(_root.GetProperty("samplers")[index.GetInt32()]) : DefaultSampler;
        return new GltfTexture(ReadImage(source), sampler);
    }

    // The texture's image: Assetyard's cooked texture, when it has one in its extension
    private static int? GetSource(JsonElement texture)
    {
        if (texture.TryGetProperty("extensions", out var extensions) &&
            extensions.TryGetProperty(CookedTextureExtension, out var cooked) &&
            cooked.TryGetProperty("source", out var cookedSource))
        {
            return cookedSource.GetInt32();
        }

        return texture.TryGetProperty("source", out var source) ? source.GetInt32() : null;
    }

    private static GltfSampler ReadSampler(JsonElement sampler)
    {
        // The numbers are OpenGL's
        var minification = GetInt(sampler, "minFilter", 9987);
        return new GltfSampler(
            GetInt(sampler, "magFilter", 9729) == 9728 ? GpuSamplerFilterMode.Nearest : GpuSamplerFilterMode.Linear,
            minification is 9728 or 9984 or 9986 ? GpuSamplerFilterMode.Nearest : GpuSamplerFilterMode.Linear,
            minification is 9986 or 9987 ? GpuSamplerMipmapMode.Linear : GpuSamplerMipmapMode.Nearest,
            minification is not (9728 or 9729),
            GetAddressMode(GetInt(sampler, "wrapS", 10497)),
            GetAddressMode(GetInt(sampler, "wrapT", 10497)));
    }

    private static GpuSamplerAddressMode GetAddressMode(int value)
    {
        return value switch
        {
            33071 => GpuSamplerAddressMode.ClampToEdge,
            33648 => GpuSamplerAddressMode.MirroredRepeat,
            _ => GpuSamplerAddressMode.Repeat
        };
    }

    // Only the images that a material uses
    private int ReadImage(int index)
    {
        if (_imageIndices.TryGetValue(index, out var result))
        {
            return result;
        }

        var image = _root.GetProperty("images")[index];
        if (!image.TryGetProperty("bufferView", out var view))
        {
            throw new InvalidDataException("It has images in other files, which isn't supported.");
        }

        result = _images.Count;
        var name = GetName(image);
        var isCookedTexture = image.TryGetProperty("mimeType", out var mediaType) && mediaType.ValueEquals(CookedTextureMediaType);
        _images.Add(new GltfImage(name.Length > 0 ? name : $"{index}", GetBufferView(view.GetInt32(), out _), isCookedTexture));
        _imageIndices.Add(index, result);
        return result;
    }

    private void ReadMesh(
        string name,
        int meshIndex,
        int node,
        int skin)
    {
        var primitiveIndex = -1;
        foreach (var primitive in _root.GetProperty("meshes")[meshIndex].GetProperty("primitives").EnumerateArray())
        {
            primitiveIndex++;
            var isSkinned = skin >= 0 && primitive.GetProperty("attributes").TryGetProperty("JOINTS_0", out _);
            var firstJoint = isSkinned ? GetFirstJointOfSkin(skin) : GetFirstJointOfNode(node);
            var jointCount = isSkinned ? _root.GetProperty("skins")[skin].GetProperty("joints").GetArrayLength() : 0;

            // Bones move a mesh from how it was bound to them, whatever its own node says. At rest they usually haven't moved it, so all
            // of them have the same matrix
            var transform = _joints[firstJoint].InverseBind * _matrices[_joints[firstJoint].Node];

            // A mirrored object's faces turn around, so their indices do too. Objects with the same mesh share everything else
            var isMirrored = transform.GetDeterminant() < 0;
            var key = (meshIndex, primitiveIndex, isMirrored, jointCount);
            if (!_ranges.TryGetValue(key, out var range))
            {
                range = ReadPrimitive(primitive, isMirrored, jointCount);
                _ranges.Add(key, range);
            }

            var firstMorphVertex = 0;
            GpuModelMorphOffset[]? morph = null;
            if (range.Targets.Length != _nodes[node].MorphWeights.Length)
            {
                throw new InvalidDataException("The .glb file is damaged: the parts of a mesh have different morph targets.");
            }

            if (range.Targets.Length > 0)
            {
                // Objects with the same mesh can have other weights. The first offset is for vertices without morph targets
                firstMorphVertex = _morphs.Count == 0 ? 1 : checked(_morphs[^1].FirstVertex + _morphs[^1].VertexCount);
                _morphs.Add(new GltfMorph(node, firstMorphVertex, range.Targets));
                morph = GetMorphAtRest(range.Targets, _nodes[node].MorphWeights);
            }

            var partMin = new Vector3(float.PositiveInfinity);
            var partMax = new Vector3(float.NegativeInfinity);
            foreach (var index in range.Indices)
            {
                var vertex = range.Vertices[index - range.FirstVertex];
                vertex.Position += morph?[vertex.MorphVertex].Position ?? Vector3.Zero;
                var position = isSkinned ? GetPositionAtRest(vertex, firstJoint) : Vector3.Transform(vertex.Position, transform);
                partMin = Vector3.Min(partMin, position);
                partMax = Vector3.Max(partMax, position);
            }

            _min = Vector3.Min(_min, partMin);
            _max = Vector3.Max(_max, partMax);

            // The errors are in the units of the mesh, and the transform scales it into the model
            var scale = GpuModelPart.GetLargestScale(transform);
            var material = GetInt(primitive, "material", -1);
            _parts.Add(new GpuModelPart(
                name,
                material >= 0 ? _materials[material] : _defaultMaterial ??= new GpuModelMaterial(),
                transform,
                range.FirstIndex,
                range.Indices.Length,
                firstJoint,
                firstMorphVertex)
            {
                LevelsOfDetail =
                [
                    new GpuModelLevelOfDetail(range.FirstIndex, range.Indices.Length, 0),
                    .. range.Levels.Select(level => level with { Error = level.Error * scale })
                ],
                BoundsMin = partMin,
                BoundsMax = partMax
            });
        }
    }

    private static GpuModelMorphOffset[] GetMorphAtRest(GpuModelMorphOffset[][] targets, ImmutableArray<float> weights)
    {
        var result = new GpuModelMorphOffset[targets[0].Length];
        for (var i = 0; i < targets.Length; i++)
        {
            for (var j = 0; j < result.Length && weights[i] != 0; j++)
            {
                result[j].Position += targets[i][j].Position * weights[i];
            }
        }

        return result;
    }

    private Vector3 GetPositionAtRest(in GpuModelVertex vertex, int firstJoint)
    {
        var position = vertex.Position;
        var (joints, weights) = (vertex.Joints, vertex.Weights);
        return (Move(joints.X, weights.X) + Move(joints.Y, weights.Y) + Move(joints.Z, weights.Z) + Move(joints.W, weights.W)) / ushort.MaxValue;

        Vector3 Move(ushort index, ushort weight)
        {
            var joint = _joints[firstJoint + index];
            return weight == 0 ? Vector3.Zero : Vector3.Transform(position, joint.InverseBind * _matrices[joint.Node]) * weight;
        }
    }

    // An object without bones has one joint: itself
    private int GetFirstJointOfNode(int node)
    {
        if (!_firstJoints.TryGetValue((-1, node), out var first))
        {
            first = _joints.Count;
            _joints.Add(new GltfJoint(node, Matrix4x4.Identity));
            _firstJoints.Add((-1, node), first);
        }

        return first;
    }

    private int GetFirstJointOfSkin(int skinIndex)
    {
        if (_firstJoints.TryGetValue((skinIndex, -1), out var first))
        {
            return first;
        }

        var skin = _root.GetProperty("skins")[skinIndex];
        var nodes = skin.GetProperty("joints").EnumerateArray().Select(item => item.GetInt32()).ToArray();
        var size = 16;
        var matrices = skin.TryGetProperty("inverseBindMatrices", out var accessor) ? ReadAccessor(accessor.GetInt32(), out size) : null;
        if (nodes.Length is 0 or > ushort.MaxValue ||
            nodes.Any(node => node < 0 || node >= _nodes.Length) ||
            size != 16 ||
            (matrices != null && matrices.Length / size < nodes.Length))
        {
            throw new InvalidDataException("The .glb file is damaged: the bones of a skeleton don't fit together.");
        }

        first = _joints.Count;
        for (var i = 0; i < nodes.Length; i++)
        {
            _joints.Add(new GltfJoint(nodes[i], matrices == null ? Matrix4x4.Identity : GetMatrix(matrices.AsSpan(i * size, size))));
        }

        _firstJoints.Add((skinIndex, -1), first);
        return first;
    }

    private GpuModelAnimation ReadAnimation(JsonElement animation)
    {
        var channels = ImmutableArray.CreateBuilder<GltfChannel>();
        var samplers = animation.GetProperty("samplers");
        foreach (var channel in animation.GetProperty("channels").EnumerateArray())
        {
            var target = channel.GetProperty("target");
            GltfProperty? property = target.GetProperty("path").GetString() switch
            {
                "translation" => GltfProperty.Translation,
                "rotation" => GltfProperty.Rotation,
                "scale" => GltfProperty.Scale,
                "weights" => GltfProperty.MorphWeight,
                _ => null
            };
            // Others are for extensions
            if (property is { } known && target.TryGetProperty("node", out var node))
            {
                channels.AddRange(ReadChannels(samplers[channel.GetProperty("sampler").GetInt32()], node.GetInt32(), known));
            }
        }

        var duration = channels.Count == 0 ? 0 : channels.Max(channel => channel.Times[^1]);
        return new GpuModelAnimation(GetName(animation), TimeSpan.FromSeconds(duration), channels.ToImmutable());
    }

    // One, or with morph targets, one for each of them
    private List<GltfChannel> ReadChannels(
        JsonElement sampler,
        int node,
        GltfProperty property)
    {
        var interpolation = sampler.TryGetProperty("interpolation", out var value) ? value.GetString() : "LINEAR";
        var kind = interpolation switch
        {
            "LINEAR" => GltfInterpolation.Linear,
            "STEP" => GltfInterpolation.Step,
            "CUBICSPLINE" => GltfInterpolation.CubicSpline,
            _ => throw new InvalidDataException($"It has an animation with an interpolation that isn't supported: {interpolation}.")
        };
        var times = ReadAccessor(sampler.GetProperty("input").GetInt32(), out var timeSize);
        var numbers = ReadAccessor(sampler.GetProperty("output").GetInt32(), out var size);
        var valueCount = times.Length * (kind == GltfInterpolation.CubicSpline ? 3 : 1);
        var targetCount = property == GltfProperty.MorphWeight && node >= 0 && node < _nodes.Length ? _nodes[node].MorphWeights.Length : 1;
        if (node < 0 || node >= _nodes.Length ||
            timeSize != 1 ||
            size != (property switch { GltfProperty.Rotation => 4, GltfProperty.MorphWeight => 1, _ => 3 }) ||
            numbers.Length / size != (long)valueCount * targetCount ||
            times.Any(time => !float.IsFinite(time) || time < 0) ||
            !times.SequenceEqual(times.Order()))
        {
            throw new InvalidDataException("The .glb file is damaged: the keyframes of an animation don't fit together.");
        }

        if (property == GltfProperty.MorphWeight)
        {
            // Each keyframe has the weights of all targets; with cubic splines, all of their tangents, then all weights, then all tangents
            return Enumerable.Range(0, targetCount).Select(target => new GltfChannel(
                node,
                property,
                kind,
                times,
                [.. Enumerable.Range(0, valueCount).Select(i => new Vector4(numbers[(i * targetCount) + target], 0, 0, 0))],
                target)).ToList();
        }

        var values = new Vector4[valueCount];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = new Vector4(new Vector3(numbers.AsSpan(i * size, 3)), size == 4 ? numbers[(i * size) + 3] : 0);
        }

        return [new GltfChannel(node, property, kind, times, values)];
    }

    private MeshRange ReadPrimitive(
        JsonElement primitive,
        bool isMirrored,
        int jointCount)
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

        ReadJoints(attributes, jointCount, vertices);
        var targets = ReadTargets(primitive, count);
        var indices = primitive.TryGetProperty("indices", out var accessor)
            ? ReadIndices(accessor.GetInt32(), count)
            : GetOwnIndices(count);
        if (indices.Length % 3 != 0)
        {
            throw new InvalidDataException($"The .glb file is damaged: a mesh of triangles has {indices.Length} indices.");
        }

        // Faces without normals get vertices of their own below, which the levels of detail don't use
        var levels = normals == null ? [] : ReadLevelsOfDetail(primitive, count);
        if (normals == null)
        {
            // Each face is flat, so faces can't share vertices
            vertices = [.. indices.Select(index => vertices[index])];
            targets = [.. targets.Select(target => indices.Select(index => target[index]).ToArray())];
            indices = GetOwnIndices(vertices.Length);
            for (var i = 0; i < vertices.Length; i += 3)
            {
                var (a, b, c) = (vertices[i].Position, vertices[i + 1].Position, vertices[i + 2].Position);
                var normal = GetNormal(a, b, c);
                vertices[i].Normal = vertices[i + 1].Normal = vertices[i + 2].Normal = normal;
                foreach (var target in targets)
                {
                    var morphed = GetNormal(a + target[i].Position, b + target[i + 1].Position, c + target[i + 2].Position);
                    target[i].Normal = target[i + 1].Normal = target[i + 2].Normal = morphed - normal;
                }
            }
        }

        for (var i = 0; i < vertices.Length && targets.Length > 0; i++)
        {
            vertices[i].MorphVertex = (uint)i;
        }

        var firstIndex = _indexCount;
        AddIndices(indices, isMirrored);
        var levelRanges = new List<GpuModelLevelOfDetail>();
        foreach (var (levelIndices, error) in levels)
        {
            levelRanges.Add(new GpuModelLevelOfDetail(_indexCount, levelIndices.Length, error));
            AddIndices(levelIndices, isMirrored);
        }

        var range = new MeshRange(_vertexCount, vertices, firstIndex, indices, targets, levelRanges);
        _vertices.Add(vertices);
        _vertexCount = checked(_vertexCount + vertices.Length);
        return range;
    }

    // All meshes are in the same buffers on the GPU, so their indices count from the first vertex of all. Changed in place and kept as
    // they are: they can be large
    private void AddIndices(uint[] indices, bool isMirrored)
    {
        for (var i = 0; i < indices.Length; i += 3)
        {
            var (second, third) = isMirrored ? (indices[i + 2], indices[i + 1]) : (indices[i + 1], indices[i + 2]);
            indices[i] += (uint)_vertexCount;
            indices[i + 1] = second + (uint)_vertexCount;
            indices[i + 2] = third + (uint)_vertexCount;
        }

        _indices.Add(indices);
        _indexCount = checked(_indexCount + indices.Length);
    }

    // The triangles of each level of detail that Assetyard made, over the primitive's vertices, and how far they are from its own, in
    // the units of the mesh
    private List<(uint[] Indices, float Error)> ReadLevelsOfDetail(JsonElement primitive, int vertexCount)
    {
        var result = new List<(uint[] Indices, float Error)>();
        if (!primitive.TryGetProperty("extensions", out var extensions) ||
            !extensions.TryGetProperty(LevelsOfDetailExtension, out var extension) ||
            !extension.TryGetProperty("levels", out var levels))
        {
            return result;
        }

        foreach (var level in levels.EnumerateArray())
        {
            var indices = ReadIndices(level.GetProperty("indices").GetInt32(), vertexCount);
            var error = GetFloat(level, "error", float.NaN);
            if (indices.Length % 3 != 0 || !(error >= 0) || !float.IsFinite(error))
            {
                throw new InvalidDataException("The .glb file is damaged: a level of detail of a mesh.");
            }

            result.Add((indices, error));
        }

        return result;
    }

    // For triangles that don't share vertices
    private static uint[] GetOwnIndices(int count)
    {
        var result = new uint[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = (uint)i;
        }

        return result;
    }

    private static Vector3 GetNormal(
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a);
        return normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : Vector3.UnitY;
    }

    private GpuModelMorphOffset[][] ReadTargets(JsonElement primitive, int vertexCount)
    {
        if (!primitive.TryGetProperty("targets", out var targets))
        {
            return [];
        }

        var result = new List<GpuModelMorphOffset[]>();
        foreach (var target in targets.EnumerateArray())
        {
            if (target.EnumerateObject().Any(attribute => attribute.Name is not ("POSITION" or "NORMAL" or "TANGENT")))
            {
                _ignored.Add("morph targets that change colors or UV maps");
            }

            var positions = ReadOffsets(target, "POSITION", vertexCount);
            var normals = ReadOffsets(target, "NORMAL", vertexCount);
            var offsets = new GpuModelMorphOffset[vertexCount];
            for (var i = 0; i < vertexCount; i++)
            {
                offsets[i] = new GpuModelMorphOffset(
                    positions == null ? Vector3.Zero : new Vector3(positions.AsSpan(i * 3, 3)),
                    normals == null ? Vector3.Zero : new Vector3(normals.AsSpan(i * 3, 3)));
            }

            result.Add(offsets);
        }

        return [.. result];
    }

    private float[]? ReadOffsets(
        JsonElement target,
        string name,
        int vertexCount)
    {
        if (!target.TryGetProperty(name, out var accessor))
        {
            return null;
        }

        var result = ReadAccessor(accessor.GetInt32(), out var size, vertexCount);
        return size == 3 ? result : throw new InvalidDataException("The .glb file is damaged: a morph target doesn't fit its mesh.");
    }

    private void ReadJoints(
        JsonElement attributes,
        int jointCount,
        GpuModelVertex[] vertices)
    {
        if (jointCount == 0)
        {
            foreach (ref var vertex in vertices.AsSpan())
            {
                vertex.Weights = new UShort4(ushort.MaxValue, 0, 0, 0);
            }

            return;
        }

        if (attributes.TryGetProperty("JOINTS_1", out _))
        {
            _ignored.Add("more than four bones for a vertex");
        }

        var (_, data, stride, count) = GetAccessor(attributes.GetProperty("JOINTS_0").GetInt32(), out var componentType, out var size);
        var weights = ReadAccessor(attributes.GetProperty("WEIGHTS_0").GetInt32(), out var weightSize);
        if (size != 4 || weightSize != 4 || componentType is not (5121 or 5123) || count != vertices.Length || weights.Length / 4 != count)
        {
            throw new InvalidDataException("The .glb file is damaged: the bones of a mesh don't fit its vertices.");
        }

        Span<ushort> joints = stackalloc ushort[4];
        for (var i = 0; i < count; i++)
        {
            var element = data.Span[(i * stride)..];
            var weight = Vector4.Max(new Vector4(weights.AsSpan(i * 4, 4)), Vector4.Zero);
            for (var j = 0; j < 4; j++)
            {
                joints[j] = componentType == 5121 ? element[j] : BinaryPrimitives.ReadUInt16LittleEndian(element[(j * 2)..]);
                if (joints[j] >= jointCount)
                {
                    // Checked here, because the GPU doesn't. Without a weight, it doesn't matter which one it is
                    joints[j] = weight[j] > 0
                        ? throw new InvalidDataException($"The .glb file is damaged: bone {joints[j]} of {jointCount}.")
                        : (ushort)0;
                }
            }

            var sum = Vector4.Dot(weight, Vector4.One);
            weight = sum > 0 && float.IsFinite(sum) ? weight / sum * ushort.MaxValue : new Vector4(ushort.MaxValue, 0, 0, 0);
            vertices[i].Joints = new UShort4(joints[0], joints[1], joints[2], joints[3]);
            vertices[i].Weights = new UShort4(
                (ushort)MathF.Round(weight.X), (ushort)MathF.Round(weight.Y), (ushort)MathF.Round(weight.Z), (ushort)MathF.Round(weight.W));
        }
    }

    private float[]? ReadAttribute(
        JsonElement attributes,
        string name,
        out int size)
    {
        size = 0;
        return attributes.TryGetProperty(name, out var accessor) ? ReadAccessor(accessor.GetInt32(), out size) : null;
    }

    private uint[] ReadIndices(int accessorIndex, int vertexCount)
    {
        var (accessor, data, stride, count) = GetAccessor(accessorIndex, out var componentType, out var size);
        if (size != 1 || accessor.TryGetProperty("sparse", out _))
        {
            throw new InvalidDataException("The .glb file is damaged: a mesh's indices aren't single numbers.");
        }

        var result = new uint[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = (uint)ReadIndex(data.Span[(i * stride)..], componentType, vertexCount);
        }

        return result;
    }

    private static int ReadIndex(
        ReadOnlySpan<byte> element,
        int componentType,
        int vertexCount)
    {
        var index = componentType switch
        {
            5121 => element[0],
            5123 => BinaryPrimitives.ReadUInt16LittleEndian(element),
            5125 => BinaryPrimitives.ReadUInt32LittleEndian(element),
            _ => throw new InvalidDataException($"The .glb file is damaged: indices of type {componentType}.")
        };
        // Checked here, because the GPU doesn't
        return index < vertexCount ? (int)index : throw new InvalidDataException($"The .glb file is damaged: vertex {index} of {vertexCount}.");
    }

    // With an expected count, it can be sparse: 0 or other data, where only some elements are replaced, as morph targets often are
    private float[] ReadAccessor(
        int accessorIndex,
        out int size,
        int expectedCount = -1)
    {
        var accessor = _root.GetProperty("accessors")[accessorIndex];
        if (expectedCount < 0)
        {
            return ReadNumbers(GetAccessor(accessorIndex, out var type, out size), type, size);
        }

        size = GetSize(accessor);
        var componentType = accessor.GetProperty("componentType").GetInt32();
        if (accessor.GetProperty("count").GetInt32() != expectedCount)
        {
            throw new InvalidDataException("The .glb file is damaged: a morph target doesn't fit its mesh.");
        }

        var result = accessor.TryGetProperty("bufferView", out _)
            ? ReadNumbers(GetData(accessor, accessor, componentType, size, expectedCount), componentType, size)
            : new float[checked(expectedCount * size)];
        if (!accessor.TryGetProperty("sparse", out var sparse))
        {
            return result;
        }

        var count = sparse.GetProperty("count").GetInt32();
        var (indices, indexType) = (sparse.GetProperty("indices"), sparse.GetProperty("indices").GetProperty("componentType").GetInt32());
        var (_, indexData, indexStride, _) = GetData(accessor, indices, indexType, 1, count);
        var values = ReadNumbers(GetData(accessor, sparse.GetProperty("values"), componentType, size, count), componentType, size);
        for (var i = 0; i < count; i++)
        {
            var index = ReadIndex(indexData.Span[(i * indexStride)..], indexType, expectedCount);
            values.AsSpan(i * size, size).CopyTo(result.AsSpan(index * size));
        }

        return result;
    }

    private static float[] ReadNumbers(
        (JsonElement Accessor, ReadOnlyMemory<byte> Data, int Stride, int Count) source,
        int componentType,
        int size)
    {
        var (accessor, data, stride, count) = source;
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
                    (5120, true) => MathF.Max((sbyte)component[0] / 127f, -1),
                    (5121, true) => component[0] / 255f,
                    (5122, true) => MathF.Max(BinaryPrimitives.ReadInt16LittleEndian(component) / 32767f, -1),
                    (5123, true) => BinaryPrimitives.ReadUInt16LittleEndian(component) / 65535f,
                    (5120, false) => (sbyte)component[0],
                    (5121, false) => component[0],
                    (5122, false) => BinaryPrimitives.ReadInt16LittleEndian(component),
                    (5123, false) => BinaryPrimitives.ReadUInt16LittleEndian(component),
                    _ => throw new InvalidDataException($"It has numbers of a type that isn't supported (glTF component type {componentType}).")
                };
            }
        }

        return result;
    }

    private (JsonElement Accessor, ReadOnlyMemory<byte> Data, int Stride, int Count) GetAccessor(
        int index,
        out int componentType,
        out int size)
    {
        var accessor = _root.GetProperty("accessors")[index];
        componentType = accessor.GetProperty("componentType").GetInt32();
        size = GetSize(accessor);
        if (accessor.TryGetProperty("sparse", out _) || !accessor.TryGetProperty("bufferView", out _))
        {
            throw new InvalidDataException("It has sparse data outside of morph targets, which isn't supported.");
        }

        return GetData(accessor, accessor, componentType, size, accessor.GetProperty("count").GetInt32());
    }

    private static int GetSize(JsonElement accessor)
    {
        return accessor.GetProperty("type").GetString() switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT4" => 16,
            var type => throw new InvalidDataException($"The .glb file is damaged: a mesh has data of type {type}.")
        };
    }

    // The place is the accessor itself, or a part of a sparse one
    private (JsonElement Accessor, ReadOnlyMemory<byte> Data, int Stride, int Count) GetData(
        JsonElement accessor,
        JsonElement place,
        int componentType,
        int size,
        int count)
    {
        var viewData = GetBufferView(place.GetProperty("bufferView").GetInt32(), out var view);
        var elementSize = GetComponentSize(componentType) * size;
        var stride = GetInt(view, "byteStride", elementSize);
        var data = viewData[GetInt(place, "byteOffset", 0)..];
        if (count < 1 || stride < elementSize || ((long)(count - 1) * stride) + elementSize > data.Length)
        {
            throw new InvalidDataException("The .glb file is damaged: a mesh's data is outside of the file.");
        }

        return (accessor, data, stride, count);
    }

    private ReadOnlyMemory<byte> GetBufferView(int index, out JsonElement view)
    {
        view = _root.GetProperty("bufferViews")[index];
        if (!view.TryGetProperty("extensions", out var extensions) ||
            !(extensions.TryGetProperty(MeshDecoder.Extension, out var compression) || extensions.TryGetProperty(MeshDecoder.OlderExtension, out compression)))
        {
            return GetBuffer(view);
        }

        // Compressed, with its own buffer: the view's is where the bytes would be without compression, which has no bytes in the file
        if (!_decompressedViews.TryGetValue(index, out var bytes))
        {
            var count = compression.GetProperty("count").GetInt32();
            var stride = compression.GetProperty("byteStride").GetInt32();
            var mode = compression.GetProperty("mode").GetString() ?? string.Empty;
            var filter = compression.TryGetProperty("filter", out var value) ? value.GetString() ?? string.Empty : "NONE";
            var decompressed = new byte[checked(count * stride)];
            MeshDecoder.Decode(GetBuffer(compression).Span, decompressed, count, stride, mode, filter);
            bytes = decompressed;
            _decompressedViews.Add(index, bytes);
        }

        return bytes;
    }

    // The bytes that a buffer view, or a compressed one's extension, points to
    private ReadOnlyMemory<byte> GetBuffer(JsonElement view)
    {
        var buffer = view.GetProperty("buffer").GetInt32();
        if (buffer != 0 || _root.GetProperty("buffers")[0].TryGetProperty("uri", out _))
        {
            throw new InvalidDataException("It has data in other files, which isn't supported.");
        }

        return _binary.Slice(GetInt(view, "byteOffset", 0), view.GetProperty("byteLength").GetInt32());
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

    // A part of a mesh, and where it is among all vertices and indices, with its levels of detail after it, with their errors in the
    // units of the mesh. Objects with the same mesh share it
    private sealed record MeshRange(
        int FirstVertex,
        GpuModelVertex[] Vertices,
        int FirstIndex,
        uint[] Indices,
        GpuModelMorphOffset[][] Targets,
        List<GpuModelLevelOfDetail> Levels);
}
