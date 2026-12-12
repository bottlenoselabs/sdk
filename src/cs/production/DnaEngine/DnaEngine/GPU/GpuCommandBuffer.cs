// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuCommandBuffer : Poolable<GpuCommandBuffer>
{
#pragma warning disable CA2213
    private readonly GpuCopyPass _copyPass;
#pragma warning restore CA2213
    private readonly int[] _vertexUniformSizes = new int[4];
    private readonly int[] _fragmentUniformSizes = new int[4];
    private readonly int[] _computeUniformSizes = new int[4];
    private bool _isSubmitted;

    public GpuDevice Device { get; }

    public SDL_GPUCommandBuffer* HandleTyped { get; private set; }

    internal ReadOnlySpan<int> VertexUniformSizes => _vertexUniformSizes;

    internal ReadOnlySpan<int> FragmentUniformSizes => _fragmentUniformSizes;

    internal ReadOnlySpan<int> ComputeUniformSizes => _computeUniformSizes;

    internal GpuCommandBuffer(GpuDevice device)
    {
        Device = device;
        HandleTyped = null;
        _copyPass = new GpuCopyPass(this);
    }

    public bool TryGetSwapchainTexture(
        Window window,
        [NotNullWhen(true)] out GpuTexture? swapchainTexture)
    {
        if (!CheckNotSubmitted("GpuCommandBuffer.TryGetSwapchainTexture"))
        {
            swapchainTexture = null;
            return false;
        }

        if (window.IsOccluded)
        {
            swapchainTexture = null;
            return false;
        }

        if (Application.Current.TestSession != null)
        {
            return window.Swapchain!.TryGetTestTexture(out swapchainTexture);
        }

        SDL_GPUTexture* textureSwapchainHandle;
        uint width;
        uint height;

        var waitStart = Stopwatch.GetTimestamp();
        var isAcquired = SDL_WaitAndAcquireGPUSwapchainTexture(
            HandleTyped,
            (SDL_Window*)window.Handle,
            &textureSwapchainHandle,
            &width,
            &height);
        window.Swapchain?.AddWait(Stopwatch.GetTimestamp() - waitStart);
        if (!isAcquired)
        {
            Error.NativeFunctionFailed(nameof(SDL_WaitAndAcquireGPUSwapchainTexture));
            swapchainTexture = null;
            return false;
        }

        if (textureSwapchainHandle == null)
        {
            swapchainTexture = null;
            return false;
        }

        swapchainTexture = window.Swapchain!.Texture;
        swapchainTexture.UpdateTextureSwapchain(textureSwapchainHandle, (int)width, (int)height);
        return true;
    }

    public GpuRenderPass BeginRenderPass(
        in GpuRenderTargetInfoDepthStencil? depthStencilTargetInfo = null,
        params Span<GpuRenderTargetInfoColor> colorTargetInfos)
    {
        _ = CheckNotSubmitted("GpuCommandBuffer.BeginRenderPass");
        if (Checks.IsEnabled && colorTargetInfos.IsEmpty && depthStencilTargetInfo == null)
        {
            Checks.Fail("GpuCommandBuffer.BeginRenderPass begins a render pass with a color render target or a depth-stencil one, and it has neither.");
        }

        SDL_GPUDepthStencilTargetInfo* depthStencilInfoPointer;
        if (depthStencilTargetInfo == null)
        {
            depthStencilInfoPointer = null;
        }
        else
        {
            var destination = default(SDL_GPUDepthStencilTargetInfo);
            depthStencilInfoPointer = &destination;

            var source = depthStencilTargetInfo.Value;
            destination.texture = (SDL_GPUTexture*)(source.Texture?.Handle ?? IntPtr.Zero);
            destination.layer = source.Layer;
            destination.cycle = source.IsTextureCycled;
            destination.clear_depth = source.ClearDepth;
            destination.clear_stencil = source.ClearStencil;
            destination.load_op = (SDL_GPULoadOp)source.LoadOperation;
            destination.store_op = (SDL_GPUStoreOp)source.StoreOp;
            destination.stencil_load_op = (SDL_GPULoadOp)source.StencilLoadOperation;
            destination.stencil_store_op = (SDL_GPUStoreOp)source.StencilStoreOp;
        }

        var colorTargetInfosPointer = stackalloc SDL_GPUColorTargetInfo[colorTargetInfos.Length];
        for (var i = 0; i < colorTargetInfos.Length; i++)
        {
            ref var source = ref colorTargetInfos[i];
            ref var destination = ref colorTargetInfosPointer[i];
            destination.texture = (SDL_GPUTexture*)(source.Texture?.Handle ?? IntPtr.Zero);
            destination.mip_level = (uint)source.MipMapLevel;
            destination.layer_or_depth_plane = (uint)source.LayerOrDepthPlane;
            destination.clear_color = source.ClearColor.ToSdl();
            destination.load_op = (SDL_GPULoadOp)source.LoadOperation;
            destination.store_op = (SDL_GPUStoreOp)source.StoreOp;
            destination.resolve_texture = (SDL_GPUTexture*)(source.ResolveTexture?.Handle ?? IntPtr.Zero);
            destination.resolve_mip_level = (uint)source.ResolveMipMapLevel;
            destination.resolve_layer = (uint)source.ResolveLayer;
            destination.cycle = source.IsTextureCycled;
            destination.cycle_resolve_texture = source.IsResolveTextureCycled;
        }

        var handle = SDL_BeginGPURenderPass(
            HandleTyped, colorTargetInfosPointer, (uint)colorTargetInfos.Length, depthStencilInfoPointer);
        if (handle == null)
        {
            _ = Error.NativeFunctionFailed(nameof(SDL_BeginGPURenderPass));
        }

        var renderPass = Device.PoolRenderPass.GetOrCreate()!;
        renderPass.Handle = handle;
        renderPass.CommandBuffer = this;
        return renderPass;
    }

    public GpuCopyPass BeginCopyPass()
    {
        _ = CheckNotSubmitted("GpuCommandBuffer.BeginCopyPass");

        var handle = SDL_BeginGPUCopyPass(HandleTyped);
        _copyPass.Begin(handle);
        return _copyPass;
    }

    public GpuComputePass BeginComputePass(in GpuComputePassParameters parameters)
    {
        _ = CheckNotSubmitted("GpuCommandBuffer.BeginComputePass");

        var textureWriteBindingsCount = parameters.TextureWriteBindings.Length;
        var textureWriteBindings =
            stackalloc SDL_GPUStorageTextureReadWriteBinding[textureWriteBindingsCount];
        for (var i = 0; i < textureWriteBindingsCount; i++)
        {
            ref var source = ref parameters.TextureWriteBindings[i];
            ref var destination = ref textureWriteBindings[i];
            destination.texture = source.Texture.HandleTyped;
            destination.mip_level = (uint)source.MipMapLevelIndex;
            destination.layer = (uint)source.LayerOrDepthIndex;
            destination.cycle = source.IsCycled;
        }

        var dataBufferWriteBindingsCount = parameters.DataBufferWriteBindings.Length;
        var dataBufferWriteBindings =
            stackalloc SDL_GPUStorageBufferReadWriteBinding[dataBufferWriteBindingsCount];
        for (var i = 0; i < dataBufferWriteBindingsCount; i++)
        {
            ref var source = ref parameters.DataBufferWriteBindings[i];
            ref var destination = ref dataBufferWriteBindings[i];
            destination.buffer = source.Buffer.HandleTyped;
            destination.cycle = source.IsCycled;
        }

        var handle = SDL_BeginGPUComputePass(
            HandleTyped,
            textureWriteBindings,
            (uint)textureWriteBindingsCount,
            dataBufferWriteBindings,
            (uint)dataBufferWriteBindingsCount);
        if (handle == null)
        {
            _ = Error.NativeFunctionFailed(nameof(SDL_BeginGPUComputePass));
        }

        var computePass = Device.PoolComputePass.GetOrCreate()!;
        computePass.Handle = handle;
        computePass.CommandBuffer = this;
        return computePass;
    }

    public void PushVertexShaderUniformMatrix(in Matrix4x4 matrix, int slotIndex = 0)
    {
        fixed (Matrix4x4* pointer = &matrix)
        {
            SDL_PushGPUVertexUniformData(HandleTyped, (uint)slotIndex, pointer, (uint)sizeof(Matrix4x4));
        }

        _vertexUniformSizes[slotIndex] = sizeof(Matrix4x4);
    }

    public void PushFragmentShaderUniformColor(in Rgba32F color, int slotIndex = 0)
    {
        fixed (Rgba32F* pointer = &color)
        {
            SDL_PushGPUFragmentUniformData(HandleTyped, (uint)slotIndex, pointer, (uint)sizeof(Rgba32F));
        }

        _fragmentUniformSizes[slotIndex] = sizeof(Rgba32F);
    }

    public void PushVertexShaderUniformData<T>(in T data, int slotIndex = 0)
        where T : unmanaged
    {
        fixed (T* pointer = &data)
        {
            SDL_PushGPUVertexUniformData(HandleTyped, (uint)slotIndex, pointer, (uint)sizeof(T));
        }

        _vertexUniformSizes[slotIndex] = sizeof(T);
    }

    public void PushFragmentShaderUniformData<T>(in T data, int slotIndex = 0)
        where T : unmanaged
    {
        fixed (T* pointer = &data)
        {
            SDL_PushGPUFragmentUniformData(HandleTyped, (uint)slotIndex, pointer, (uint)sizeof(T));
        }

        _fragmentUniformSizes[slotIndex] = sizeof(T);
    }

    public void PushComputeShaderUniformData<T>(in T data, int slotIndex = 0)
        where T : unmanaged
    {
        fixed (T* pointer = &data)
        {
            SDL_PushGPUComputeUniformData(HandleTyped, (uint)slotIndex, pointer, (uint)sizeof(T));
        }

        _computeUniformSizes[slotIndex] = sizeof(T);
    }

    public void Cancel()
    {
        if (!CheckNotSubmitted("GpuCommandBuffer.Cancel"))
        {
            return;
        }

        if (!SDL_CancelGPUCommandBuffer(HandleTyped))
        {
            var error = Error.NativeFunctionFailed(nameof(SDL_CancelGPUCommandBuffer));
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GpuCommandBuffer.Cancel cancels a command buffer that has no swapchain texture yet, and this one can't be cancelled: {error.Message}");
            }

            return;
        }

        HandleTyped = null;
        _ = TryToReturnToPool();
    }

    public void Submit()
    {
        SubmitCore();
        _ = TryToReturnToPool();
    }

    public Result<GpuFence> SubmitWithFence()
    {
        if (!CheckNotSubmitted("GpuCommandBuffer.SubmitWithFence"))
        {
            return new Error(ErrorCode.NotSupported, "The command buffer is submitted already.");
        }

        var handle = SDL_SubmitGPUCommandBufferAndAcquireFence(HandleTyped);

        HandleTyped = null;
        _ = TryToReturnToPool();
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_SubmitGPUCommandBufferAndAcquireFence));
        }

        return new GpuFence(Device, handle);
    }

    public void BlitTexture(GpuBlitInfo info)
    {
        var blitInfo = default(SDL_GPUBlitInfo);
        blitInfo.source.texture = info.Source.Texture.HandleTyped;
        blitInfo.source.mip_level = (uint)info.Source.MipMapLevel;
        blitInfo.source.layer_or_depth_plane = (uint)info.Source.LayerOrDepthPlane;
        blitInfo.source.x = (uint)info.Source.Bounds.X;
        blitInfo.source.y = (uint)info.Source.Bounds.Y;
        blitInfo.source.w = (uint)info.Source.Bounds.Width;
        blitInfo.source.h = (uint)info.Source.Bounds.Height;
        blitInfo.destination.texture = info.Destination.Texture.HandleTyped;
        blitInfo.destination.mip_level = (uint)info.Destination.MipMapLevel;
        blitInfo.destination.layer_or_depth_plane = (uint)info.Destination.LayerOrDepthPlane;
        blitInfo.destination.x = (uint)info.Destination.Bounds.X;
        blitInfo.destination.y = (uint)info.Destination.Bounds.Y;
        blitInfo.destination.w = (uint)info.Destination.Bounds.Width;
        blitInfo.destination.h = (uint)info.Destination.Bounds.Height;
        blitInfo.load_op = (SDL_GPULoadOp)info.LoadOperation;
        blitInfo.clear_color = info.ClearColor.ToSdl();
        blitInfo.flip_mode = (SDL_FlipMode)info.FlipMode;
        blitInfo.filter = (SDL_GPUFilter)info.FilterMode;
        blitInfo.cycle = info.IsDestinationTextureCycled;
        SDL_BlitGPUTexture(HandleTyped, &blitInfo);
    }

    public void GenerateMipmaps(GpuTexture texture)
    {
        SDL_GenerateMipmapsForGPUTexture(HandleTyped, texture.HandleTyped);
    }

    internal void EndRenderPass(GpuRenderPass renderPass)
    {
        _ = CheckNotSubmitted("GpuRenderPass.End");
        _ = renderPass.TryToReturnToPool();
    }

    internal void Set(SDL_GPUCommandBuffer* handle)
    {
        HandleTyped = handle;
        _isSubmitted = false;
        Array.Clear(_vertexUniformSizes);
        Array.Clear(_fragmentUniformSizes);
        Array.Clear(_computeUniformSizes);
    }

    internal bool CheckNotSubmitted(string function)
    {
        if (!Checks.IsEnabled || !_isSubmitted)
        {
            return true;
        }

        Checks.Fail($"{function} is for a command buffer that isn't submitted yet, and this one was submitted already.");
        return false;
    }

    protected override void Reset()
    {
        SubmitCore();
        _isSubmitted = false;
    }

    private void SubmitCore()
    {
        if (HandleTyped == null)
        {
            return;
        }

        var isSubmitted = Interlocked.CompareExchange(ref _isSubmitted, true, false);
        if (isSubmitted)
        {
            _ = CheckNotSubmitted("GpuCommandBuffer.Submit");
            return;
        }

        var isSuccess = SDL_SubmitGPUCommandBuffer(HandleTyped);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SubmitGPUCommandBuffer));
        }

        HandleTyped = null;
    }
}
