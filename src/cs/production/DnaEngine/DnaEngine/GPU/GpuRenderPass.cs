// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuRenderPass : Poolable<GpuRenderPass>
{
#pragma warning disable SA1401
    internal SDL_GPURenderPass* Handle;
#pragma warning restore SA1401

    private GpuGraphicsPipeline? _pipeline;

    public GpuDevice Device { get; }

    public GpuCommandBuffer CommandBuffer { get; internal set; }

    internal GpuRenderPass(GpuDevice device)
    {
        Device = device;
        CommandBuffer = null!;
        Handle = null;
    }

    public void BindPipeline(GpuGraphicsPipeline pipeline)
    {
        SDL_BindGPUGraphicsPipeline(Handle, (SDL_GPUGraphicsPipeline*)pipeline.Handle);
        _pipeline = pipeline;
    }

    public void BindVertexBuffer(GpuDataBuffer vertexBuffer, int offset = 0)
    {
        var bufferBinding = default(SDL_GPUBufferBinding);
        bufferBinding.buffer = (SDL_GPUBuffer*)vertexBuffer.Handle;
        bufferBinding.offset = (uint)offset;
        SDL_BindGPUVertexBuffers(Handle, 0, &bufferBinding, 1);
    }

    public void BindIndexBuffer(
        GpuDataBuffer buffer,
        int offset = 0,
        int indexElementSize = 2)
    {
        if (Checks.IsEnabled && indexElementSize != 2 && indexElementSize != 4)
        {
            Checks.Fail($"GpuRenderPass.BindIndexBuffer takes indexes of 2 or 4 bytes, not {indexElementSize}.");
            return;
        }

        var indexElementSize2 = indexElementSize == 2
            ? SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_16BIT
            : SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT;

        var bufferBindingIndex = default(SDL_GPUBufferBinding);
        var handle = buffer?.Handle ?? IntPtr.Zero;
        bufferBindingIndex.buffer = (SDL_GPUBuffer*)handle;
        bufferBindingIndex.offset = (uint)offset;

        SDL_BindGPUIndexBuffer(Handle, &bufferBindingIndex, indexElementSize2);
    }

    public void BindVertexStorageBuffer(GpuDataBuffer buffer, int slotIndex = 0)
    {
        var handle = (SDL_GPUBuffer*)buffer.Handle;
        SDL_BindGPUVertexStorageBuffers(Handle, (uint)slotIndex, &handle, 1);
    }

    public void BindFragmentStorageBuffer(GpuDataBuffer buffer, int slotIndex = 0)
    {
        var handle = (SDL_GPUBuffer*)buffer.Handle;
        SDL_BindGPUFragmentStorageBuffers(Handle, (uint)slotIndex, &handle, 1);
    }

    public void BindFragmentSampler(
        GpuTexture texture,
        GpuSampler sampler,
        int slotIndex = 0)
    {
        if (Checks.IsEnabled && (texture.Usages & GpuTextureUsages.Sampler) == 0)
        {
            Checks.Fail($"GpuRenderPass.BindFragmentSampler takes a texture made with GpuTextureUsages.Sampler, and {texture.AssetName ?? "this one"} has {texture.Usages}.");
            return;
        }

        var samplerBinding = default(SDL_GPUTextureSamplerBinding);
        samplerBinding.texture = (SDL_GPUTexture*)texture.Handle;
        samplerBinding.sampler = (SDL_GPUSampler*)sampler.Handle;
        SDL_BindGPUFragmentSamplers(Handle, (uint)slotIndex, &samplerBinding, 1);
    }

    public void SetViewport(in GpuViewport viewport)
    {
        fixed (GpuViewport* pointer = &viewport)
        {
            var pointerCasted = (SDL_GPUViewport*)pointer;
            SDL_SetGPUViewport(Handle, pointerCasted);
        }
    }

    public void SetScissorRectangle(in Rectangle rectangle)
    {
        fixed (Rectangle* pointer = &rectangle)
        {
            var pointerCasted = (SDL_Rect*)pointer;
            SDL_SetGPUScissor(Handle, pointerCasted);
        }
    }

    public void SetStencilReference(byte value)
    {
        SDL_SetGPUStencilReference(Handle, value);
    }

    public void BindFragmentStorageTexture(GpuTexture texture, int slotIndex = 0)
    {
        if (Checks.IsEnabled && (texture.Usages & GpuTextureUsages.GraphicsStorageRead) == 0)
        {
            Checks.Fail($"GpuRenderPass.BindFragmentStorageTexture takes a texture made with GpuTextureUsages.GraphicsStorageRead, and {texture.AssetName ?? "this one"} has {texture.Usages}.");
            return;
        }

        var handle = texture.HandleTyped;
        SDL_BindGPUFragmentStorageTextures(Handle, (uint)slotIndex, &handle, 1);
    }

    public void DrawPrimitives(
        int vertexCount,
        int instanceCount,
        int firstVertexIndex,
        int firstInstanceId)
    {
        if (!CheckBeforeDrawing(nameof(DrawPrimitives)))
        {
            return;
        }

        SDL_DrawGPUPrimitives(
            Handle,
            (uint)vertexCount,
            (uint)instanceCount,
            (uint)firstVertexIndex,
            (uint)firstInstanceId);
    }

    public void DrawPrimitivesIndexed(
        int indexCount,
        int instanceCount,
        int firstIndex,
        int vertexOffset,
        int firstInstanceId)
    {
        if (!CheckBeforeDrawing(nameof(DrawPrimitivesIndexed)))
        {
            return;
        }

        SDL_DrawGPUIndexedPrimitives(
            Handle,
            (uint)indexCount,
            (uint)instanceCount,
            (uint)firstIndex,
            vertexOffset,
            (uint)firstInstanceId);
    }

    public void DrawPrimitivesIndirect(
        GpuDataBuffer buffer,
        int offset = 0,
        int drawCount = 1)
    {
        if (!CheckBeforeDrawing(nameof(DrawPrimitivesIndirect)))
        {
            return;
        }

        SDL_DrawGPUPrimitivesIndirect(
            Handle,
            buffer.HandleTyped,
            (uint)offset,
            (uint)drawCount);
    }

    public void DrawPrimitivesIndexedIndirect(
        GpuDataBuffer buffer,
        int offset = 0,
        int drawCount = 1)
    {
        if (!CheckBeforeDrawing(nameof(DrawPrimitivesIndexedIndirect)))
        {
            return;
        }

        SDL_DrawGPUIndexedPrimitivesIndirect(
            Handle,
            buffer.HandleTyped,
            (uint)offset,
            (uint)drawCount);
    }

    public void End()
    {
        Device.EndRenderPassTryInternal(this);
        _ = TryToReturnToPool();
    }

    protected override void Reset()
    {
        Device.EndRenderPassTryInternal(this);
        _pipeline = null;
    }

    private bool CheckBeforeDrawing(string function)
    {
        if (_pipeline == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GpuRenderPass.{function} draws with the graphics pipeline that BindPipeline bound, and none is bound.");
            }

            return false;
        }

        Device.CheckUniformSizes(_pipeline, CommandBuffer.VertexUniformSizes, CommandBuffer.FragmentUniformSizes);
        return true;
    }
}
