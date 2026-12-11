// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Outpost;

internal sealed class BlockRenderer : IDisposable
{
    public const int VertexCount = 36;

    private readonly GpuDataBuffer _vertexBuffer;
    private readonly GpuGraphicsPipeline _pipeline;

    private BlockRenderer(GpuDataBuffer vertexBuffer, GpuGraphicsPipeline pipeline)
    {
        _vertexBuffer = vertexBuffer;
        _pipeline = pipeline;
    }

    public static bool TryCreate(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out BlockRenderer? renderer)
    {
        renderer = null;
        var vertices = CreateVertices();
        GpuGraphicsPipeline? pipeline = null;
        GpuDataBuffer? vertexBuffer = null;
        try
        {
            if (!TryCreatePipeline(device, window, out pipeline) || !TryUpload(device, vertices, out vertexBuffer))
            {
                return false;
            }

            renderer = new BlockRenderer(vertexBuffer, pipeline);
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

    public void Draw(
        GpuRenderPass renderPass,
        World world,
        Matrix4x4 viewProjection)
    {
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        world.Run(new DrawBlocksSystem { RenderPass = renderPass, ViewProjection = viewProjection });
    }

    public void Dispose()
    {
        _pipeline.Dispose();
        _vertexBuffer.Dispose();
    }

    private static BlockVertex[] CreateVertices()
    {
        var vertices = new List<BlockVertex>(VertexCount);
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
                vertices.Add(new BlockVertex(corners[corner], normal));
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
            if (!device.LoadGraphicsShader("Shaders/Block", GpuGraphicsShaderStage.Vertex).TryGetValue(out vertexShader) ||
                !device.LoadGraphicsShader("Shaders/Block", GpuGraphicsShaderStage.Fragment).TryGetValue(out fragmentShader))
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
            options.SetVertexAttributes<BlockVertex>();
            options.SetVertexBufferDescription<BlockVertex>();
            options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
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

    private static bool TryUpload(
        GpuDevice device,
        BlockVertex[] vertices,
        [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer)
    {
        var bytes = MemoryMarshal.AsBytes(vertices.AsSpan());
        if (!device.CreateDataBuffer<BlockVertex>(vertices.Length, "Block vertices").TryGetValue(out vertexBuffer))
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
