// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A buffer that the shaders of a <see cref="GpuComputePass" /> change.
/// </summary>
[PublicAPI]
public record struct GpuComputePassBindingDataBufferReadWrite
{
    /// <summary>
    ///     The buffer, created with <see cref="GpuDataBufferUsages.ComputeStorageWrite" />.
    /// </summary>
    public GpuDataBuffer Buffer;

    /// <summary>
    ///     Whether SDL can give the shaders other memory when the GPU still uses the buffer's. What was in the buffer is lost then, so only for
    ///     shaders that write all of it.
    /// </summary>
    public bool IsCycled;
}
