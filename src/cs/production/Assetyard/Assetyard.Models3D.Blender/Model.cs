// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     A 3D model, described by a script that Assetyard runs: <c>Crate.model.cs</c> is cooked with Blender to <c>Crate.glb</c>. End the
///     script with <see cref="Save" />.
/// </summary>
public sealed class Model
{
    /// <summary>
    ///     The version of the JSON, also in Assetyard's model.py. Change both when a script's JSON changes in a way that the other's
    ///     previous version can't read.
    /// </summary>
    internal const int Format = 5;

    private const string OutputVariable = "ASSETYARD_MODEL_OUTPUT";

    private readonly List<ModelObject> _objects = [];
    private readonly List<Animation> _animations = [];

    /// <summary>
    ///     Gets the objects.
    /// </summary>
    public IReadOnlyList<ModelObject> Objects => _objects;

    /// <summary>
    ///     Gets the animations.
    /// </summary>
    public IReadOnlyList<Animation> Animations => _animations;

    /// <summary>
    ///     Gets or sets how many frames a second of animation has. Keyframes move to the nearest frame, and the .glb file has a value
    ///     for each frame.
    /// </summary>
    public int FramesPerSecond { get; set; } = 30;

    /// <summary>
    ///     Adds an object with a surface.
    /// </summary>
    /// <param name="name">The object's name, unique in the model.</param>
    /// <param name="mesh">The mesh, which can still be changed afterwards.</param>
    /// <param name="materials">The materials. Faces have the first one unless they say otherwise.</param>
    public MeshObject AddMesh(
        string name,
        Mesh mesh,
        params Material[] materials)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(materials);
        CheckName(name);
        var result = new MeshObject(this, name, mesh, materials);
        _objects.Add(result);
        return result;
    }

    /// <summary>
    ///     Adds a skeleton, which moves meshes.
    /// </summary>
    /// <param name="name">The object's name, unique in the model.</param>
    public SkeletonObject AddSkeleton(string name)
    {
        CheckName(name);
        var result = new SkeletonObject(this, name);
        _objects.Add(result);
        return result;
    }

    /// <summary>
    ///     Adds an animation.
    /// </summary>
    /// <param name="name">The animation's name, unique in the model.</param>
    public Animation AddAnimation(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_animations.Any(animation => animation.Name == name))
        {
            throw new ArgumentException($"The model already has an animation named {name}", nameof(name));
        }

        var result = new Animation(this, name);
        _animations.Add(result);
        return result;
    }

    /// <summary>
    ///     Gives the model to Assetyard, which cooks it. When the script is run in another way, such as in a debugger, only checks it.
    /// </summary>
    public void Save()
    {
        var path = Environment.GetEnvironmentVariable(OutputVariable);
        if (string.IsNullOrEmpty(path))
        {
            Write(Stream.Null);
            Console.WriteLine($"The model has {_objects.Count} object(s) and {_animations.Count} animation(s). To make its .glb file, run: assetyard cook");
            return;
        }

        using var stream = File.Create(path);
        Write(stream);
    }

    internal void Write(Stream stream)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(FramesPerSecond, 1);
        CheckReferences();

        using var json = new Utf8JsonWriter(stream);
        json.WriteStartObject();
        json.WriteNumber("format", Format);
        json.WriteNumber("frames_per_second", FramesPerSecond);
        json.WriteStartArray("materials");
        foreach (var material in GetMaterials())
        {
            json.WriteStartObject();
            json.WriteString("name", material.Name);
            json.WritePropertyName("color");
            json.WriteVector(material.Color);
            WriteTexture(json, material, "texture", material.Texture);
            WriteAlpha(json, material);
            WriteTexture(json, material, "normal_texture", material.NormalTexture);
            json.WriteNumber("normal_strength", material.NormalStrength);
            json.WriteBoolean("texture_sharp", material.IsTextureSharp);
            json.WriteNumber("roughness", material.Roughness);
            WriteTexture(json, material, "roughness_texture", material.RoughnessTexture);
            json.WriteNumber("metallic", material.Metallic);
            WriteTexture(json, material, "metallic_texture", material.MetallicTexture);
            WriteTexture(json, material, "occlusion_texture", material.OcclusionTexture);
            if (material.Emissive is not { X: >= 0 and <= 1, Y: >= 0 and <= 1, Z: >= 0 and <= 1 })
            {
                throw new InvalidOperationException($"The emissive color of the material {material.Name} isn't from 0 to 1: {material.Emissive}");
            }

            json.WritePropertyName("emissive");
            json.WriteVector(material.Emissive);
            WriteTexture(json, material, "emissive_texture", material.EmissiveTexture);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("objects");
        _objects.ForEach(item => item.Write(json));
        json.WriteEndArray();
        json.WriteStartArray("animations");
        _animations.ForEach(animation => animation.Write(json));
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteAlpha(Utf8JsonWriter json, Material material)
    {
        if (material.Opacity is not (>= 0 and <= 1) || material.AlphaCutoff is not (>= 0 and <= 1))
        {
            throw new InvalidOperationException($"The opacity and alpha cutoff of the material {material.Name} aren't both from 0 to 1");
        }

        if (material is { AlphaMode: AlphaMode.Mask, Texture: null })
        {
            throw new InvalidOperationException($"The material {material.Name} has holes where its texture is see-through, but it has no texture");
        }

        json.WriteString("alpha_mode", material.AlphaMode switch
        {
            AlphaMode.Opaque => "OPAQUE",
            AlphaMode.Mask => "MASK",
            AlphaMode.Blend => "BLEND",
            _ => throw new InvalidOperationException($"{material.Name}: no such alpha mode: {material.AlphaMode}")
        });
        json.WriteNumber("opacity", material.Opacity);
        json.WriteNumber("alpha_cutoff", material.AlphaCutoff);
    }

    private void CheckName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_objects.Any(existing => existing.Name == name))
        {
            throw new ArgumentException($"The model already has an object named {name}", nameof(name));
        }
    }

    // Blender reads more kinds of images, but .glb files only have these
    private static void WriteTexture(
        Utf8JsonWriter json,
        Material material,
        string property,
        string? path)
    {
        if (path != null && Path.GetExtension(path).ToUpperInvariant() is not (".PNG" or ".JPG" or ".JPEG"))
        {
            throw new InvalidOperationException($"The {property.Replace('_', ' ')} of the material {material.Name} isn't a .png or .jpg file: {path}");
        }

        json.WriteString(property, path);
    }

    private List<Material> GetMaterials()
    {
        var materials = _objects.OfType<MeshObject>().SelectMany(item => item.Materials).Distinct().ToList();
        var duplicate = materials.GroupBy(material => material.Name).FirstOrDefault(group => group.Count() > 1);
        return duplicate == null ? materials : throw new InvalidOperationException($"The model has several materials named {duplicate.Key}");
    }

    // JSON refers to objects by name, so one of another model would silently become this model's object with that name
    private void CheckReferences()
    {
        foreach (var item in _objects)
        {
            var references = new[] { item.Parent, (item as MeshObject)?.Skeleton };
            if (references.FirstOrDefault(reference => reference != null && reference.Model != this) is { } other)
            {
                throw new InvalidOperationException($"{item.Name} refers to {other.Name}, which is in another model");
            }

            var seen = new HashSet<ModelObject>();
            for (var current = item; current != null; current = current.Parent)
            {
                if (!seen.Add(current))
                {
                    throw new InvalidOperationException($"{item.Name} has parents that go around in a circle");
                }
            }
        }
    }
}
