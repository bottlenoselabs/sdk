// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Tells when the GPU is done with a <see cref="GpuCommandBuffer" />, such as to read what it downloaded. To get one, call
///     <see cref="GpuCommandBuffer.TrySubmitWithFence" />.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuFence : GpuResource<SDL_GPUFence>
{
    /// <summary>
    ///     Gets a value indicating whether the GPU is done with the command buffer. It doesn't wait.
    /// </summary>
    public bool IsDone => SDL_QueryGPUFence(Device.HandleTyped, HandleTyped);

    internal GpuFence(GpuDevice device, SDL_GPUFence* handle)
        : base(device, handle)
    {
    }

    /// <summary>
    ///     Blocks until the GPU is done with the command buffer.
    /// </summary>
    /// <returns><c>true</c> if it's done; <c>false</c> if waiting failed, such as when the GPU was lost.</returns>
    public bool TryWait()
    {
        var handle = HandleTyped;
        if (!SDL_WaitForGPUFences(Device.HandleTyped, true, &handle, 1))
        {
            Error.NativeFunctionFailed(nameof(SDL_WaitForGPUFences));
            return false;
        }

        return true;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        SDL_ReleaseGPUFence(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
