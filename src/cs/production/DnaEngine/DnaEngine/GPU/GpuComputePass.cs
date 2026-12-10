// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuComputePass : Poolable<GpuComputePass>
{
#pragma warning disable SA1401
    internal SDL_GPUComputePass* Handle;
#pragma warning restore SA1401

    private GpuComputeShader? _shader;

    public GpuDevice Device { get; }

    public GpuCommandBuffer CommandBuffer { get; internal set; }

    internal GpuComputePass(GpuDevice device)
    {
        Device = device;
        CommandBuffer = null!;
        Handle = null;
    }

    public void BindShader(GpuComputeShader computeShader)
    {
        _shader = computeShader;
        SDL_BindGPUComputePipeline(Handle, computeShader.HandleTyped);
    }

    public void BindSampler(
        GpuTexture texture,
        GpuSampler sampler,
        int slotIndex = 0)
    {
        if (Checks.IsEnabled && (texture.Usages & GpuTextureUsages.Sampler) == 0)
        {
            Checks.Fail($"GpuComputePass.BindSampler takes a texture made with GpuTextureUsages.Sampler, and {texture.AssetName ?? "this one"} has {texture.Usages}.");
            return;
        }

        var binding = default(SDL_GPUTextureSamplerBinding);
        binding.texture = (SDL_GPUTexture*)texture.Handle;
        binding.sampler = (SDL_GPUSampler*)sampler.Handle;
        SDL_BindGPUComputeSamplers(Handle, (uint)slotIndex, &binding, 1);
    }

    public void BindStorageTexture(GpuTexture texture, int slotIndex = 0)
    {
        if (Checks.IsEnabled && (texture.Usages & GpuTextureUsages.ComputeStorageRead) == 0)
        {
            Checks.Fail($"GpuComputePass.BindStorageTexture takes a texture made with GpuTextureUsages.ComputeStorageRead, and {texture.AssetName ?? "this one"} has {texture.Usages}.");
            return;
        }

        var handle = texture.HandleTyped;
        SDL_BindGPUComputeStorageTextures(Handle, (uint)slotIndex, &handle, 1);
    }

    public void BindStorageBuffer(GpuDataBuffer buffer, int slotIndex = 0)
    {
        var handle = (SDL_GPUBuffer*)buffer.Handle;
        SDL_BindGPUComputeStorageBuffers(Handle, (uint)slotIndex, &handle, 1);
    }

    public void Dispatch(
        int workGroupsCountX,
        int workGroupsCountY,
        int workGroupsCountZ)
    {
        if (_shader != null)
        {
            Device.CheckUniformSizes(_shader, CommandBuffer.ComputeUniformSizes);
        }

        SDL_DispatchGPUCompute(
            Handle, (uint)workGroupsCountX, (uint)workGroupsCountY, (uint)workGroupsCountZ);
    }

    public void End()
    {
        Device.EndComputePassTryInternal(this);
        _ = TryToReturnToPool();
    }

    protected override void Reset()
    {
        _shader = null;
        Device.EndComputePassTryInternal(this);
    }
}
