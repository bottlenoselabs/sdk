// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What the shaders of a <see cref="GpuComputePass" /> change.
/// </summary>
[PublicAPI]
public ref struct GpuComputePassParameters
{
    /// <summary>
    ///     The textures, by their slot among those that the shaders change.
    /// </summary>
    public Span<GpuComputePassBindingTextureReadWrite> TextureWriteBindings;

    /// <summary>
    ///     The buffers, by their slot among those that the shaders change.
    /// </summary>
    public Span<GpuComputePassBindingDataBufferReadWrite> DataBufferWriteBindings;
}
