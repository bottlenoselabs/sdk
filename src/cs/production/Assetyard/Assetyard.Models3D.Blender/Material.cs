// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     How a surface looks: a color, optionally with a texture, and how it reflects light.
/// </summary>
/// <param name="name">The material's name, unique in its model.</param>
/// <param name="color">The color as linear red, green and blue, from 0 to 1.</param>
public sealed class Material(string name, Vector3 color)
{
    private AlphaMode? _alphaMode;

    /// <summary>
    ///     Gets the material's name, unique in its model.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    ///     Gets or sets the color as linear red, green and blue, from 0 to 1.
    /// </summary>
    public Vector3 Color { get; set; } = color;

    /// <summary>
    ///     Gets or sets the path of an image to put on the surface: a .png or .jpg file, relative to the script, such as
    ///     <c>../Textures/Wood.png</c>. It's multiplied with <see cref="Color" />, so use white for the image's own colors. The faces'
    ///     <see cref="MeshFace.TexCoords" /> say which part of the image goes where.
    /// </summary>
    public string? Texture { get; set; }

    /// <summary>
    ///     Gets or sets how opaque the surface is with <see cref="AlphaMode.Blend" />, from 0, invisible, to 1. It's multiplied with the
    ///     opacity of <see cref="Texture" />.
    /// </summary>
    public float Opacity { get; set; } = 1;

    /// <summary>
    ///     Gets or sets whether the surface has see-through parts. Unless it's set, it's <see cref="AlphaMode.Blend" /> when
    ///     <see cref="Opacity" /> is less than 1, and <see cref="AlphaMode.Opaque" /> otherwise, even when the texture has see-through parts.
    /// </summary>
    public AlphaMode AlphaMode
    {
        get => _alphaMode ?? (Opacity < 1 ? AlphaMode.Blend : AlphaMode.Opaque);
        set => _alphaMode = value;
    }

    /// <summary>
    ///     Gets or sets the least opacity of the texture that's visible with <see cref="AlphaMode.Mask" />, from 0 to 1.
    /// </summary>
    public float AlphaCutoff { get; set; } = 0.5f;

    /// <summary>
    ///     Gets or sets the path of a normal map, an image of which way small bumps face: a .png or .jpg file, relative to the script. It
    ///     goes where <see cref="Texture" /> does. Green is up, as in Blender and OpenGL; in one made for DirectX, bumps look like dents.
    /// </summary>
    public string? NormalTexture { get; set; }

    /// <summary>
    ///     Gets or sets how strong the bumps of <see cref="NormalTexture" /> are: 0 for flat, 1 for as they are in the image.
    /// </summary>
    public float NormalStrength { get; set; } = 1;

    /// <summary>
    ///     Gets or sets whether the textures' pixels stay sharp squares up close, as in pixel art, instead of blurring together.
    /// </summary>
    public bool IsTextureSharp { get; set; }

    /// <summary>
    ///     Gets or sets how rough the surface is, from 0, a mirror, to 1.
    /// </summary>
    public float Roughness { get; set; } = 0.8f;

    /// <summary>
    ///     Gets or sets the path of an image to use instead of <see cref="Roughness" />: a .png or .jpg file, relative to the script, from
    ///     black for a mirror to white. Only its green counts, so it can be the same image as <see cref="MetallicTexture" /> and
    ///     <see cref="OcclusionTexture" />, as in those called ORM or ARM.
    /// </summary>
    public string? RoughnessTexture { get; set; }

    /// <summary>
    ///     Gets or sets how metallic the surface is: 0 for anything else, 1 for metal.
    /// </summary>
    public float Metallic { get; set; }

    /// <summary>
    ///     Gets or sets the path of an image to use instead of <see cref="Metallic" />: a .png or .jpg file, relative to the script, white
    ///     where the surface is metal and black elsewhere. Only its blue counts.
    /// </summary>
    public string? MetallicTexture { get; set; }

    /// <summary>
    ///     Gets or sets the path of an image of how much light from all around reaches the surface: a .png or .jpg file, relative to the
    ///     script, darker in creases. Only its red counts.
    /// </summary>
    public string? OcclusionTexture { get; set; }

    /// <summary>
    ///     Gets or sets the light the surface gives off by itself, as linear red, green and blue, from 0 to 1. It glows in the dark, but
    ///     only lights other surfaces if the game makes it.
    /// </summary>
    public Vector3 Emissive { get; set; }

    /// <summary>
    ///     Gets or sets the path of an image to use instead of <see cref="Emissive" />: a .png or .jpg file, relative to the script, black
    ///     where the surface doesn't glow.
    /// </summary>
    public string? EmissiveTexture { get; set; }
}
