// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     What the opacity of a <see cref="GpuModelMaterial" /> means: the base color's, times its texture's.
/// </summary>
[PublicAPI]
public enum GpuModelAlphaMode
{
    /// <summary>
    ///     Nothing: the surface is opaque.
    /// </summary>
    Opaque,

    /// <summary>
    ///     The surface has holes where the opacity is less than <see cref="GpuModelMaterial.AlphaCutoff" />, such as around leaves. Use
    ///     <c>discard</c> there in the fragment shader.
    /// </summary>
    Mask,

    /// <summary>
    ///     The surface is see-through, such as glass. Draw it after everything else, with a pipeline that blends.
    /// </summary>
    Blend
}
