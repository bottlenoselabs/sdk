// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Runs ComputeTextures.shader.cs twice, the second time with what the first one wrote, and draws the result with Textures.shader.cs.
/// </summary>
internal sealed class ComputeTextureGame(string computeShaderPath) : TextureGame(Path.Combine(Path.GetDirectoryName(computeShaderPath)!, "Textures.shader"))
{
    private readonly List<GpuDataBuffer> _buffers = [];

    protected override void AddSlots()
    {
        if (!Device.TryCreateComputeShader("ComputeTextures", File.ReadAllBytes(computeShaderPath), out var shader))
        {
            throw new InvalidOperationException("Creating the compute shader failed.");
        }

        var nearest = CreateSampler(GpuSamplerFilterMode.Nearest, GpuSamplerAddressMode.Repeat);
        var linear = CreateSampler(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.Repeat);
        var clamped = CreateSampler(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.ClampToEdge);
        var (first, second, tints) = (CreateTexture(0), CreateTexture(1), AddBuffer(ComputeTextureUniforms.CreateTints()));
        var pixels = CreateTexture(6, GpuTextureUsages.ComputeStorageRead);
        for (var i = 0; i < 2; i++)
        {
            // In two formats, as Vulkan's shaders can be for only one
            var newFirst = CreateWritableTexture(GpuTextureFormat.R8G8B8A8_UNORM);
            var newSecond = CreateWritableTexture(GpuTextureFormat.R16G16B16A16_FLOAT);
            var newTints = AddBuffer(new Vector4[ComputeTextureUniforms.Height]);

            var commandBuffer = Device.GetCommandBuffer();
            commandBuffer.PushComputeShaderUniformData(ComputeTextureUniforms.Create());
            var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
            {
                TextureWriteBindings = [new() { Texture = newFirst }, new() { Texture = newSecond }],
                DataBufferWriteBindings = [new() { Buffer = newTints }]
            });
            computePass.BindShader(shader);
            computePass.BindSampler(first, nearest);
            computePass.BindSampler(second, linear, 1);
            computePass.BindStorageTexture(pixels);
            computePass.BindStorageBuffer(tints);
            computePass.Dispatch(
                (ComputeTextureUniforms.Width + ComputeTextureUniforms.ThreadsX - 1) / ComputeTextureUniforms.ThreadsX,
                (ComputeTextureUniforms.Height + ComputeTextureUniforms.ThreadsY - 1) / ComputeTextureUniforms.ThreadsY,
                1);
            computePass.End();
            commandBuffer.Submit();
            (first, second, tints) = (newFirst, newSecond, newTints);
        }

        shader.Dispose();
        AddSlot(first, nearest);
        // The one that the shader doesn't use
        AddSlot(first, nearest);
        AddSlot(second, linear);
        AddSlot(second, clamped);
    }

    protected override void OnExit()
    {
        foreach (var buffer in _buffers)
        {
            buffer.Dispose();
        }

        base.OnExit();
    }

    private GpuTexture CreateWritableTexture(GpuTextureFormat format)
    {
        return CreateTexture(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height, format, GpuTextureUsages.Sampler | GpuTextureUsages.ComputeStorageWrite);
    }

    private GpuDataBuffer AddBuffer(Vector4[] items)
    {
        var buffer = CreateBuffer(items, GpuDataBufferUsages.ComputeStorageRead | GpuDataBufferUsages.ComputeStorageWrite);
        _buffers.Add(buffer);
        return buffer;
    }
}
