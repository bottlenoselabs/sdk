// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal sealed class BoxRenderer : IDisposable
{
    private const int VertexCount = 36;
    private const int LargestCapacity = 1 << 19;

    private readonly GpuDevice _device;
    private readonly GpuDataBuffer _vertexBuffer;
    private readonly GpuGraphicsPipeline _pipeline;
    private GpuDataBuffer? _instanceBuffer;
    private GpuTransferBuffer? _transferBuffer;
    private int _capacity;
    private int _count;

    private BoxRenderer(
        GpuDevice device,
        GpuDataBuffer vertexBuffer,
        GpuGraphicsPipeline pipeline)
    {
        _device = device;
        _vertexBuffer = vertexBuffer;
        _pipeline = pipeline;
    }

    public static bool TryCreate(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out BoxRenderer? renderer)
    {
        renderer = null;
        GpuGraphicsPipeline? pipeline = null;
        GpuDataBuffer? vertexBuffer = null;
        try
        {
            if (!TryCreatePipeline(device, window, out pipeline) || !TryUploadVertices(device, out vertexBuffer))
            {
                return false;
            }

            renderer = new BoxRenderer(device, vertexBuffer, pipeline);
            pipeline = null;
            vertexBuffer = null;
            return true;
        }
        finally
        {
            pipeline?.Dispose();
            vertexBuffer?.Dispose();
        }
    }

    public int Capacity => _capacity;

    public bool TryReserve(int boxCount)
    {
        var capacity = Math.Clamp(boxCount, 1, LargestCapacity);
        if (capacity <= _capacity)
        {
            return true;
        }

        _instanceBuffer?.Dispose();
        _transferBuffer?.Dispose();
        _capacity = 0;
        if (!_device.CreateDataBuffer<BoxInstance>(capacity, "Boxes", GpuDataBufferUsages.GraphicsStorageRead).TryGetValue(out _instanceBuffer) ||
            !_device.CreateUploadTransferBuffer(capacity * Unsafe.SizeOf<BoxInstance>()).TryGetValue(out _transferBuffer))
        {
            return false;
        }

        _capacity = capacity;
        return true;
    }

    public void Upload(GpuCommandBuffer commandBuffer, JobList<BoxInstance> boxes)
    {
        _count = 0;
        if (boxes.Count == 0 || _transferBuffer == null)
        {
            return;
        }

        var room = MemoryMarshal.Cast<byte, BoxInstance>(_transferBuffer.MapAsSpan(isCycled: true));
        var count = boxes.CopyTo(room[..Math.Min(room.Length, _capacity)]);
        _transferBuffer.Unmap();

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(_transferBuffer, 0, _instanceBuffer, 0, count * Unsafe.SizeOf<BoxInstance>(), isCycled: true);
        copyPass.End();
        _count = count;
    }

    public void Draw(
        GpuRenderPass renderPass,
        in BoxUniforms uniforms,
        in HazeUniforms haze)
    {
        if (_count == 0 || _instanceBuffer == null)
        {
            return;
        }

        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.BindVertexStorageBuffer(_instanceBuffer);
        renderPass.CommandBuffer.PushVertexShaderUniformData(uniforms);
        renderPass.CommandBuffer.PushFragmentShaderUniformData(haze);
        renderPass.DrawPrimitives(VertexCount, _count, 0, 0);
    }

    public void Dispose()
    {
        _transferBuffer?.Dispose();
        _instanceBuffer?.Dispose();
        _pipeline.Dispose();
        _vertexBuffer.Dispose();
    }

    private static BoxVertex[] CreateVertices()
    {
        var vertices = new List<BoxVertex>(VertexCount);
        ReadOnlySpan<Vector3> normals = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var normal in normals)
        {
            var across = MathF.Abs(normal.Y) > 0 ? Vector3.UnitX : Vector3.UnitY;
            var along = Vector3.Cross(normal, across);
            var center = normal / 2;
            Span<Vector3> corners =
            [
                center - (across / 2) - (along / 2),
                center + (across / 2) - (along / 2),
                center + (across / 2) + (along / 2),
                center - (across / 2) + (along / 2)
            ];
            ReadOnlySpan<int> triangles = [0, 1, 2, 0, 2, 3];
            foreach (var corner in triangles)
            {
                vertices.Add(new BoxVertex(corners[corner], normal));
            }
        }

        return [.. vertices];
    }

    private static bool TryCreatePipeline(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out GpuGraphicsPipeline? pipeline)
    {
        pipeline = null;
        GpuGraphicsShader? vertexShader = null;
        GpuGraphicsShader? fragmentShader = null;
        try
        {
            if (!device.LoadGraphicsShader("Shaders/Box", GpuGraphicsShaderStage.Vertex).TryGetValue(out vertexShader) ||
                !device.LoadGraphicsShader("Shaders/Box", GpuGraphicsShaderStage.Fragment).TryGetValue(out fragmentShader))
            {
                return false;
            }

            using var options = new GpuGraphicsPipelineOptions
            {
                VertexShader = vertexShader,
                FragmentShader = fragmentShader,
                PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
            };
            options.SetRenderTargetColor(window.Swapchain!);
            options.SetVertexAttributes<BoxVertex>();
            options.SetVertexBufferDescription<BoxVertex>();
            options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.Back;
            options.IsEnabledDepthStencilRenderTarget = true;
            options.DepthStencilRenderTargetFormat = device.SupportedDepthStencilTargetFormat;
            options.DepthStencilState.IsEnabledDepthTest = true;
            options.DepthStencilState.IsEnabledDepthWrite = true;
            options.DepthStencilState.CompareOp = GpuCompareOp.LessOrEqual;
            return device.CreateGraphicsPipeline(options).TryGetValue(out pipeline);
        }
        finally
        {
            vertexShader?.Dispose();
            fragmentShader?.Dispose();
        }
    }

    private static bool TryUploadVertices(GpuDevice device, [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer)
    {
        var bytes = MemoryMarshal.AsBytes(CreateVertices().AsSpan());
        if (!device.CreateDataBuffer<BoxVertex>(VertexCount, "Box vertices").TryGetValue(out vertexBuffer))
        {
            return false;
        }

        if (!device.CreateUploadTransferBuffer(bytes.Length).TryGetValue(out var transferBuffer))
        {
            vertexBuffer.Dispose();
            vertexBuffer = null;
            return false;
        }

        using (transferBuffer)
        {
            bytes.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            if (!device.GetCommandBuffer().TryGetValue(out var commandBuffer))
            {
                vertexBuffer.Dispose();
                vertexBuffer = null;
                return false;
            }

            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToDataBuffer(transferBuffer, 0, vertexBuffer, 0, bytes.Length);
                copyPass.End();
            }

            commandBuffer.Submit();
            return true;
        }
    }
}
