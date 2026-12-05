// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     How a <see cref="GpuModelPart" /> looks, for the game's shader to use.
/// </summary>
/// <remarks>
///     <para>
///         Each texture is to multiply with the value of the same name. Where the model has none, it's a plain one that changes nothing, so
///         one shader can draw every material.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class GpuModelMaterial
{
    internal GpuModelMaterial()
    {
    }

    /// <summary>
    ///     Gets the material's name, such as in Blender; empty when the part has no material.
    /// </summary>
    public string Name { get; internal init; } = string.Empty;

    /// <summary>
    ///     Gets the color and opacity. Linear, not sRGB.
    /// </summary>
    public Rgba32F BaseColor { get; internal init; } = new(1, 1, 1, 1);

    /// <summary>
    ///     Gets the texture of the color and opacity. Shaders read it as linear, because its format is sRGB.
    /// </summary>
    public GpuModelTexture BaseColorTexture { get; internal set; } = null!;

    /// <summary>
    ///     Gets how metallic the surface is, from 0 to 1.
    /// </summary>
    public float Metallic { get; internal init; } = 1;

    /// <summary>
    ///     Gets how rough the surface is, from 0, a mirror, to 1.
    /// </summary>
    public float Roughness { get; internal init; } = 1;

    /// <summary>
    ///     Gets the texture of <see cref="Roughness" />, in green, and <see cref="Metallic" />, in blue.
    /// </summary>
    public GpuModelTexture MetallicRoughnessTexture { get; internal set; } = null!;

    /// <summary>
    ///     Gets the light the surface gives off by itself. Linear, not sRGB.
    /// </summary>
    public Vector3 Emissive { get; internal init; }

    /// <summary>
    ///     Gets the texture of <see cref="Emissive" />. Shaders read it as linear, because its format is sRGB.
    /// </summary>
    public GpuModelTexture EmissiveTexture { get; internal set; } = null!;

    /// <summary>
    ///     Gets how strong the bumps of <see cref="NormalTexture" /> are: multiply its X and Y with this.
    /// </summary>
    public float NormalScale { get; internal init; } = 1;

    /// <summary>
    ///     Gets the normal map: the directions of small bumps, from 0 to 1 for -1 to 1. Y is up in the texture, as in OpenGL.
    /// </summary>
    public GpuModelTexture NormalTexture { get; internal set; } = null!;

    /// <summary>
    ///     Gets how strong the shadows of <see cref="OcclusionTexture" /> are, from 0 to 1.
    /// </summary>
    public float OcclusionStrength { get; internal init; } = 1;

    /// <summary>
    ///     Gets the texture of how much light from all around reaches the surface, in red: less in creases.
    /// </summary>
    public GpuModelTexture OcclusionTexture { get; internal set; } = null!;

    /// <summary>
    ///     Gets what the opacity means.
    /// </summary>
    public GpuModelAlphaMode AlphaMode { get; internal init; }

    /// <summary>
    ///     Gets the least opacity that's visible, with <see cref="GpuModelAlphaMode.Mask" />.
    /// </summary>
    public float AlphaCutoff { get; internal init; } = 0.5f;

    /// <summary>
    ///     Gets a value indicating whether the back of the faces is visible too.
    /// </summary>
    public bool IsDoubleSided { get; internal init; }

    internal GltfMaterialTextures Sources { get; init; } = new(null, null, null, null, null);
}
