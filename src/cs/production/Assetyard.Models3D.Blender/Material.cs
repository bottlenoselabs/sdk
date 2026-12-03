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
    ///     Gets or sets how metallic the surface is: 0 for anything else, 1 for metal.
    /// </summary>
    public float Metallic { get; set; }
}
