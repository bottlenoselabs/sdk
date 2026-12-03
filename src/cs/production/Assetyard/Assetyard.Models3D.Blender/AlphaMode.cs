// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     Whether a <see cref="Material" /> has see-through parts.
/// </summary>
public enum AlphaMode
{
    /// <summary>
    ///     Nothing is see-through, whatever the opacity of the texture.
    /// </summary>
    Opaque,

    /// <summary>
    ///     The surface has holes where the texture's opacity is less than <see cref="Material.AlphaCutoff" />, and is opaque elsewhere: for
    ///     leaves, grass and fences.
    /// </summary>
    Mask,

    /// <summary>
    ///     What's behind the surface shows through it, by <see cref="Material.Opacity" /> times the texture's: for glass and water. Games
    ///     have to draw these surfaces last, and from back to front, so prefer <see cref="Mask" /> where it's enough.
    /// </summary>
    Blend
}
