// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuTransferBuffer : GpuResource<SDL_GPUTransferBuffer>
{
    public int Size { get; }

    internal GpuTransferBuffer(
        GpuDevice device,
        SDL_GPUTransferBuffer* handle,
        int size)
        : base(device, handle)
    {
        Size = size;
    }

    public IntPtr MapAsPointer(bool isCycled = false)
    {
        var ptr = SDL_MapGPUTransferBuffer(
            Device.HandleTyped, HandleTyped, isCycled);
        if (ptr == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_MapGPUTransferBuffer));
            return IntPtr.Zero;
        }

        return (IntPtr)ptr;
    }

    public Span<byte> MapAsSpan(bool isCycled = false)
    {
        var ptr = SDL_MapGPUTransferBuffer(
            Device.HandleTyped, HandleTyped, isCycled);
        if (ptr == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_MapGPUTransferBuffer));
            return default;
        }

        var span = new Span<byte>(ptr, Size);
        return span;
    }

    public void Unmap()
    {
        SDL_UnmapGPUTransferBuffer(Device.HandleTyped, HandleTyped);
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_ReleaseGPUTransferBuffer(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
