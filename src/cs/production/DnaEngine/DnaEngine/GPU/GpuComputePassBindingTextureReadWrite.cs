// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A texture that the shaders of a <see cref="GpuComputePass" /> write.
/// </summary>
[PublicAPI]
public record struct GpuComputePassBindingTextureReadWrite
{
    /// <summary>
    ///     The texture, created with <see cref="GpuTextureUsages.ComputeStorageWrite" />. Not all GPUs can write every format:
    ///     <see cref="GpuTextureFormat.R8G8B8A8_UNORM" /> and <see cref="GpuTextureFormat.R16G16B16A16_FLOAT" /> always work.
    /// </summary>
    public GpuTexture Texture;

    /// <summary>
    ///     Which mipmap the shaders write. 0 is the texture in its full size.
    /// </summary>
    public int MipMapLevelIndex;

    /// <summary>
    ///     Which layer of an array of textures the shaders write, or how deep in a 3D texture. 0 for others.
    /// </summary>
    public int LayerOrDepthIndex;

    /// <summary>
    ///     Whether SDL can give the shaders other memory when the GPU still uses the texture's. What was in the texture is lost then, so only for
    ///     shaders that write all of it.
    /// </summary>
    public bool IsCycled;
}
