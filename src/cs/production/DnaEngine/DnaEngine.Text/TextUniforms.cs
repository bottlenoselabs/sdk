// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     Where a text is drawn.
/// </summary>
/// <param name="Transform">From the text's ems to the GPU's coordinates.</param>
internal readonly record struct TextVertexUniforms(Matrix4x4 Transform);

/// <summary>
///     How a text is drawn. Distances are in pixels of the font's atlas, and positive inside the glyphs.
/// </summary>
/// <param name="Color">The color of the glyphs, or of the shadow.</param>
/// <param name="OutlineColor">The color of the outline.</param>
/// <param name="AtlasSize">The atlas's width and height.</param>
/// <param name="DistanceRange">How many pixels of the atlas the distance in it goes from 0 to 1 over.</param>
/// <param name="OutlineWidth">How far the outline reaches out of the glyphs.</param>
/// <param name="Softness">How wide the shadow's edge is.</param>
/// <param name="IsShadow">Whether it draws the shadow, which is under the glyphs and their outline, instead of them.</param>
internal readonly record struct TextFragmentUniforms(
    Vector4 Color,
    Vector4 OutlineColor,
    Vector2 AtlasSize,
    float DistanceRange,
    float OutlineWidth,
    float Softness,
    uint IsShadow);
