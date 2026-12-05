// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Runs compute shaders, which calculate on the GPU without drawing. Begin one with <see cref="GpuCommandBuffer.BeginComputePass" />, with
///     the buffers and textures that the shaders change.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuComputePass : Poolable<GpuComputePass>
{
#pragma warning disable SA1401
    internal SDL_GPUComputePass* Handle;
#pragma warning restore SA1401

    private GpuComputeShader? _shader;

    /// <summary>
    ///     Gets the <see cref="GpuDevice" /> instance associated with the compute pass.
    /// </summary>
    public GpuDevice Device { get; }

    /// <summary>
    ///     Gets the <see cref="CommandBuffer" /> instance associated with the compute pass.
    /// </summary>
    public GpuCommandBuffer CommandBuffer { get; internal set; }

    internal GpuComputePass(GpuDevice device)
    {
        Device = device;
        CommandBuffer = null!;
        Handle = null;
    }

    /// <summary>
    ///     Binds the compute shader that <see cref="Dispatch" /> runs.
    /// </summary>
    /// <param name="computeShader">The compute shader.</param>
    public void BindShader(GpuComputeShader computeShader)
    {
        ArgumentNullException.ThrowIfNull(computeShader);
        _shader = computeShader;
        SDL_BindGPUComputePipeline(Handle, computeShader.HandleTyped);
    }

    /// <summary>
    ///     Binds a texture and its sampler for compute shaders to read in subsequent dispatches. In HLSL, they're a <c>Texture2D</c> and a
    ///     <c>SamplerState</c> in <c>space0</c>, with the same number. Shaders read it with <c>SampleLevel</c>.
    /// </summary>
    /// <param name="texture">The texture, created with <see cref="GpuTextureUsages.Sampler" />.</param>
    /// <param name="sampler">The sampler.</param>
    /// <param name="slotIndex">The index of the pair among the shader's textures and samplers.</param>
    /// <exception cref="ArgumentNullException"><paramref name="texture" /> or <paramref name="sampler" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="texture" /> wasn't created with <see cref="GpuTextureUsages.Sampler" />.</exception>
    public void BindSampler(
        GpuTexture texture,
        GpuSampler sampler,
        int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(sampler);
        if ((texture.Usages & GpuTextureUsages.Sampler) == 0)
        {
            throw new ArgumentException("The texture wasn't created with GpuTextureUsages.Sampler.", nameof(texture));
        }

        var binding = default(SDL_GPUTextureSamplerBinding);
        binding.texture = (SDL_GPUTexture*)texture.Handle;
        binding.sampler = (SDL_GPUSampler*)sampler.Handle;
        SDL_BindGPUComputeSamplers(Handle, (uint)slotIndex, &binding, 1);
    }

    /// <summary>
    ///     Binds a texture without a sampler for compute shaders to read in subsequent dispatches. Those that they write are given to
    ///     <see cref="GpuCommandBuffer.BeginComputePass" /> instead. In HLSL, it's a <c>Texture2D</c> in <c>space0</c>, and its register comes
    ///     after those of the textures with a sampler.
    /// </summary>
    /// <param name="texture">The texture, created with <see cref="GpuTextureUsages.ComputeStorageRead" />.</param>
    /// <param name="slotIndex">The index of the texture among those without a sampler that the shader only reads.</param>
    /// <exception cref="ArgumentNullException"><paramref name="texture" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="texture" /> wasn't created with <see cref="GpuTextureUsages.ComputeStorageRead" />.
    /// </exception>
    public void BindStorageTexture(GpuTexture texture, int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if ((texture.Usages & GpuTextureUsages.ComputeStorageRead) == 0)
        {
            throw new ArgumentException("The texture wasn't created with GpuTextureUsages.ComputeStorageRead.", nameof(texture));
        }

        var handle = texture.HandleTyped;
        SDL_BindGPUComputeStorageTextures(Handle, (uint)slotIndex, &handle, 1);
    }

    /// <summary>
    ///     Binds a storage buffer for compute shaders to read in subsequent dispatches. Those that they change are given to
    ///     <see cref="GpuCommandBuffer.BeginComputePass" /> instead. In HLSL, it's a <c>ByteAddressBuffer</c> in <c>space0</c>, and its register
    ///     comes after those of the shader's textures.
    /// </summary>
    /// <param name="buffer">The buffer, created with <see cref="GpuDataBufferUsages.ComputeStorageRead" />.</param>
    /// <param name="slotIndex">The index of the buffer among those that the shader only reads.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buffer" /> is null.</exception>
    public void BindStorageBuffer(GpuDataBuffer buffer, int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var handle = (SDL_GPUBuffer*)buffer.Handle;
        SDL_BindGPUComputeStorageBuffers(Handle, (uint)slotIndex, &handle, 1);
    }

    /// <summary>
    ///     Runs the shader for a number of thread groups. The shader says how many threads are in each: for 1000 items with 64 threads per
    ///     group, that's 16 groups.
    /// </summary>
    /// <param name="workGroupsCountX">The number of thread groups to dispatch in the X dimension.</param>
    /// <param name="workGroupsCountY">The number of thread groups to dispatch in the Y dimension.</param>
    /// <param name="workGroupsCountZ">The number of thread groups to dispatch in the Z dimension.</param>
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

    /// <summary>
    ///     Ends the compute pass.
    /// </summary>
    /// <exception cref="InvalidOperationException">The associated command buffer was submitted.</exception>
    public void End()
    {
        Device.EndComputePassTryInternal(this);
        _ = TryToReturnToPool();
    }

    /// <inheritdoc />
    protected override void Reset()
    {
        _shader = null;
        Device.EndComputePassTryInternal(this);
    }
}
