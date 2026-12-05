// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Runs Compute.shader.cs once, and draws what it made with Storage.shader.cs.
/// </summary>
internal sealed class ComputeGame(string computeShaderPath) : ShaderGame(Path.Combine(Path.GetDirectoryName(computeShaderPath)!, "Storage.shader"))
{
    private const int ColorCount = 8;

    private readonly List<GpuDataBuffer> _buffers = [];
    private GpuDataBuffer _newItems = null!;
    private GpuDataBuffer _newColors = null!;

    // 2 triangles for each of the shader's 28 columns
    protected override int VertexCount => 28 * 6;

    protected override void OnStart()
    {
        base.OnStart();
        if (!Device.TryCreateComputeShader("Compute", File.ReadAllBytes(computeShaderPath), out var shader))
        {
            throw new InvalidOperationException("Creating the compute shader failed.");
        }

        var items = AddBuffer(StorageItems.CreateItems(), GpuDataBufferUsages.ComputeStorageRead);
        var colors = AddBuffer(StorageItems.CreateColors(), GpuDataBufferUsages.ComputeStorageRead);
        const GpuDataBufferUsages usages = GpuDataBufferUsages.ComputeStorageWrite | GpuDataBufferUsages.GraphicsStorageRead;
        _newItems = AddBuffer(new StorageItem[4], usages);
        _newColors = AddBuffer(new Vector3[ColorCount], usages);
        // The one that the shader doesn't use
        var unused = AddBuffer(new Vector3[ColorCount], usages);

        var commandBuffer = Device.GetCommandBuffer();
        commandBuffer.PushComputeShaderUniformData(ComputeUniforms.Create());
        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            DataBufferWriteBindings = [new() { Buffer = _newItems }, new() { Buffer = unused }, new() { Buffer = _newColors }]
        });
        computePass.BindShader(shader);
        computePass.BindStorageBuffer(items);
        computePass.BindStorageBuffer(colors, 1);
        computePass.Dispatch((ColorCount + ComputeUniforms.ThreadsPerGroup - 1) / ComputeUniforms.ThreadsPerGroup, 1, 1);
        computePass.End();
        commandBuffer.Submit();
        shader.Dispose();
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        renderPass.BindVertexStorageBuffer(_newItems);
        renderPass.BindVertexStorageBuffer(_newItems, 1);
        renderPass.BindVertexStorageBuffer(_newColors, 2);
    }

    protected override void OnExit()
    {
        foreach (var buffer in _buffers)
        {
            buffer.Dispose();
        }

        base.OnExit();
    }

    private GpuDataBuffer AddBuffer<T>(T[] items, GpuDataBufferUsages usages)
        where T : unmanaged
    {
        var buffer = CreateBuffer(items, usages);
        _buffers.Add(buffer);
        return buffer;
    }
}
