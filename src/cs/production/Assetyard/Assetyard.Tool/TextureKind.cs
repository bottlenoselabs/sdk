// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     What an image holds, which decides what format it's cooked to, and how its mipmaps are made.
/// </summary>
internal enum TextureKind
{
    /// <summary>
    ///     Colors in sRGB, and opacity in alpha: BC7. Mipmaps average them as light, and the colors of what's more opaque count more.
    /// </summary>
    Color,

    /// <summary>
    ///     Other values from 0 to 1 in red, green, blue and alpha, such as roughness and metallic: BC7, not in sRGB. Mipmaps average each.
    /// </summary>
    Data,

    /// <summary>
    ///     A normal map: directions, with X in red and Y in green, from 0 for -1 to 1 for 1: BC5, which keeps only those two. Shaders work
    ///     out Z, which is never negative. Mipmaps average the directions, and make them 1 long again.
    /// </summary>
    Normal,

    /// <summary>
    ///     One value in red, such as occlusion or a height: BC4, which keeps only red. Mipmaps average it.
    /// </summary>
    Gray
}
