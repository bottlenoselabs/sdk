// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuFence : GpuResource<SDL_GPUFence>
{
    public bool IsDone => SDL_QueryGPUFence(Device.HandleTyped, HandleTyped);

    internal GpuFence(GpuDevice device, SDL_GPUFence* handle)
        : base(device, handle)
    {
    }

    public Result Wait()
    {
        var handle = HandleTyped;
        if (!SDL_WaitForGPUFences(Device.HandleTyped, true, &handle, 1))
        {
            return Error.NativeFunctionFailed(nameof(SDL_WaitForGPUFences));
        }

        return Result.Success;
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_ReleaseGPUFence(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
