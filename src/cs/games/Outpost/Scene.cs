// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Outpost;

/// <summary>
///     The outpost's room, of blocks that are lit from above: a floor, walls, a ceiling, crates, a terminal and the reactor's door. It's drawn with
///     depth, so the user interface in it is hidden behind what's closer.
/// </summary>
internal sealed class Scene : IDisposable
{
    // Meters, with y up; the camera looks along -z
    public static readonly Vector3 TerminalScreenCenter = new(-1.6f, 1.45f, 1.2f);
    public static readonly Quaternion TerminalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.45f);
    public static readonly Vector3 CratePosition = new(1.9f, 0.5f, 0.4f);
    public static readonly Vector3 ReactorDoorPosition = new(2.2f, 1.3f, -4.9f);
    public static readonly Vector3 BackCratePosition = new(-0.6f, 0.45f, -3.9f);

    // The room's floor, from x and z the least to the most, inside its walls
    private static readonly Vector2 RoomMinimum = new(-5, -5);
    private static readonly Vector2 RoomMaximum = new(6, 6);

    // What can't be walked through, on the floor: circles around the crates and the terminal's desk
    private static readonly (Vector2 Center, float Radius)[] Obstacles =
    [
        (new Vector2(CratePosition.X, CratePosition.Z), 0.7f),
        (new Vector2(BackCratePosition.X, BackCratePosition.Z), 0.65f),
        (OnFloor(Vector3.Transform(new Vector3(0, -1, -0.3f), CreateTerminalScreenTransform())), 0.8f)
    ];

    private static readonly Vector4 FloorColor = new(0.10f, 0.11f, 0.13f, 1);
    private static readonly Vector4 WallColor = new(0.15f, 0.16f, 0.19f, 1);
    private static readonly Vector4 CrateColor = new(0.35f, 0.28f, 0.18f, 1);
    private static readonly Vector4 MetalColor = new(0.22f, 0.25f, 0.29f, 1);
    private static readonly Vector4 DoorColor = new(0.45f, 0.30f, 0.08f, 1);

    private readonly GpuDataBuffer _vertexBuffer;
    private readonly GpuGraphicsPipeline _pipeline;
    private readonly int _vertexCount;

    private Scene(
        GpuDataBuffer vertexBuffer,
        GpuGraphicsPipeline pipeline,
        int vertexCount)
    {
        _vertexBuffer = vertexBuffer;
        _pipeline = pipeline;
        _vertexCount = vertexCount;
    }

    public static bool TryCreate(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out Scene? scene)
    {
        scene = null;
        var vertices = CreateVertices();
        GpuGraphicsPipeline? pipeline = null;
        GpuDataBuffer? vertexBuffer = null;
        try
        {
            if (!TryCreatePipeline(device, window, out pipeline) || !TryUpload(device, vertices, out vertexBuffer))
            {
                return false;
            }

            scene = new Scene(vertexBuffer, pipeline, vertices.Length);
            pipeline = null;
            vertexBuffer = null;
            return true;
        }
        finally
        {
            // What was made, if the scene wasn't
            pipeline?.Dispose();
            vertexBuffer?.Dispose();
        }
    }

    public void Draw(GpuRenderPass renderPass, Matrix4x4 viewProjection)
    {
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.CommandBuffer.PushVertexShaderUniformData(new SceneUniforms(viewProjection));
        renderPass.DrawPrimitives(_vertexCount, 1, 0, 0);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
        _vertexBuffer.Dispose();
    }

    /// <summary>
    ///     Moves a place on the floor, of something this far across, out of the walls and what's in the room.
    /// </summary>
    public static Vector2 PushOutOfObstacles(Vector2 position, float radius)
    {
        foreach (var (center, obstacleRadius) in Obstacles)
        {
            var fromCenter = position - center;
            var distance = fromCenter.Length();
            var closest = obstacleRadius + radius;
            if (distance < closest)
            {
                var away = distance > 0 ? fromCenter / distance : Vector2.UnitX;
                position = center + (away * closest);
            }
        }

        return Vector2.Clamp(position, RoomMinimum + new Vector2(radius), RoomMaximum - new Vector2(radius));
    }

    // The terminal's screen, in front of its monitor, from the screen's space to the world's
    public static Matrix4x4 CreateTerminalScreenTransform()
    {
        return Matrix4x4.CreateFromQuaternion(TerminalRotation) * Matrix4x4.CreateTranslation(TerminalScreenCenter);
    }

    private static Vector2 OnFloor(Vector3 position)
    {
        return new Vector2(position.X, position.Z);
    }

    private static SceneVertex[] CreateVertices()
    {
        var vertices = new List<SceneVertex>();
        var terminal = CreateTerminalScreenTransform();
        AddBlock(vertices, Matrix4x4.CreateScale(12, 0.1f, 12) * Matrix4x4.CreateTranslation(0.5f, -0.05f, 0.5f), FloorColor);
        AddBlock(vertices, Matrix4x4.CreateScale(12, 0.1f, 12) * Matrix4x4.CreateTranslation(0.5f, 4.05f, 0.5f), FloorColor);
        AddBlock(vertices, Matrix4x4.CreateScale(11.4f, 4, 0.2f) * Matrix4x4.CreateTranslation(0.5f, 2, RoomMinimum.Y - 0.1f), WallColor);
        AddBlock(vertices, Matrix4x4.CreateScale(11.4f, 4, 0.2f) * Matrix4x4.CreateTranslation(0.5f, 2, RoomMaximum.Y + 0.1f), WallColor);
        AddBlock(vertices, Matrix4x4.CreateScale(0.2f, 4, 11.4f) * Matrix4x4.CreateTranslation(RoomMinimum.X - 0.1f, 2, 0.5f), WallColor);
        AddBlock(vertices, Matrix4x4.CreateScale(0.2f, 4, 11.4f) * Matrix4x4.CreateTranslation(RoomMaximum.X + 0.1f, 2, 0.5f), WallColor);

        // The terminal: a desk, and a monitor whose screen is the user interface
        AddBlock(vertices, Matrix4x4.CreateScale(1.4f, 0.9f, 0.7f) * Matrix4x4.CreateTranslation(0, -1, -0.3f) * terminal, MetalColor);
        AddBlock(vertices, Matrix4x4.CreateScale(1.3f, 0.9f, 0.1f) * Matrix4x4.CreateTranslation(0, 0, -0.06f) * terminal, MetalColor);
        AddBlock(vertices, Matrix4x4.CreateScale(0.1f, 0.4f, 0.1f) * Matrix4x4.CreateTranslation(0, -0.6f, -0.1f) * terminal, MetalColor);

        // Crates, one in front of the reactor's door, which hides part of the ring on the floor in front of it
        AddBlock(vertices, Matrix4x4.CreateScale(1) * Matrix4x4.CreateTranslation(CratePosition), CrateColor);
        AddBlock(vertices, Matrix4x4.CreateScale(0.6f) * Matrix4x4.CreateRotationY(0.4f) * Matrix4x4.CreateTranslation(CratePosition + new Vector3(0.1f, 0.8f, 0)), CrateColor);
        AddBlock(vertices, Matrix4x4.CreateScale(0.9f) * Matrix4x4.CreateRotationY(-0.3f) * Matrix4x4.CreateTranslation(BackCratePosition), CrateColor);

        // The reactor's door, in the back wall
        AddBlock(vertices, Matrix4x4.CreateScale(1.6f, 2.6f, 0.2f) * Matrix4x4.CreateTranslation(ReactorDoorPosition), DoorColor);
        return [.. vertices];
    }

    // A block is a cube from -0.5 to 0.5, transformed: six faces of two triangles each
    private static void AddBlock(
        List<SceneVertex> vertices,
        Matrix4x4 transform,
        Vector4 color)
    {
        ReadOnlySpan<Vector3> normals = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var normal in normals)
        {
            // Two directions along the face, at right angles to its normal and each other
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
            var worldNormal = Vector3.Normalize(Vector3.TransformNormal(normal, transform));
            ReadOnlySpan<int> triangles = [0, 1, 2, 0, 2, 3];
            foreach (var corner in triangles)
            {
                vertices.Add(new SceneVertex(Vector3.Transform(corners[corner], transform), worldNormal, color));
            }
        }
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
            if (!device.TryLoadGraphicsShader("Shaders/Scene", GpuGraphicsShaderStage.Vertex, out vertexShader) ||
                !device.TryLoadGraphicsShader("Shaders/Scene", GpuGraphicsShaderStage.Fragment, out fragmentShader))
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
            options.SetVertexAttributes<SceneVertex>();
            options.SetVertexBufferDescription<SceneVertex>();
            options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
            options.IsEnabledDepthStencilRenderTarget = true;
            options.DepthStencilRenderTargetFormat = device.SupportedDepthStencilTargetFormat;
            options.DepthStencilState.IsEnabledDepthTest = true;
            options.DepthStencilState.IsEnabledDepthWrite = true;
            options.DepthStencilState.CompareOp = GpuCompareOp.LessOrEqual;
            return device.TryCreateGraphicsPipeline(options, out pipeline);
        }
        finally
        {
            // The pipeline keeps what it needs of them
            vertexShader?.Dispose();
            fragmentShader?.Dispose();
        }
    }

    private static bool TryUpload(
        GpuDevice device,
        SceneVertex[] vertices,
        [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer)
    {
        var bytes = MemoryMarshal.AsBytes(vertices.AsSpan());
        if (!device.TryCreateDataBuffer<SceneVertex>(vertices.Length, out vertexBuffer, "Scene vertices"))
        {
            return false;
        }

        if (!device.TryCreateUploadTransferBuffer(bytes.Length, out var transferBuffer))
        {
            vertexBuffer.Dispose();
            vertexBuffer = null;
            return false;
        }

        // SDL keeps the buffer until the GPU has copied it
        using (transferBuffer)
        {
            bytes.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            var commandBuffer = device.GetCommandBuffer();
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
