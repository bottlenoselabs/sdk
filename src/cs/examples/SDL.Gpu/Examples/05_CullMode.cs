// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/CullMode.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws two triangles whose vertices go around in opposite directions, with each way to leave out front or back faces.
/// </summary>
internal sealed class CullMode(Game game) : GpuExample(game)
{
    private static readonly (GpuGraphicsPipelineFrontFace FrontFace, GpuGraphicsPipelineCullMode CullMode, string Name)[] Modes =
    [
        (GpuGraphicsPipelineFrontFace.CounterClockwise, GpuGraphicsPipelineCullMode.None, "counter-clockwise is the front, all are drawn"),
        (GpuGraphicsPipelineFrontFace.CounterClockwise, GpuGraphicsPipelineCullMode.Front, "counter-clockwise is the front, which isn't drawn"),
        (GpuGraphicsPipelineFrontFace.CounterClockwise, GpuGraphicsPipelineCullMode.Back, "counter-clockwise is the front, the back isn't drawn"),
        (GpuGraphicsPipelineFrontFace.Clockwise, GpuGraphicsPipelineCullMode.None, "clockwise is the front, all are drawn"),
        (GpuGraphicsPipelineFrontFace.Clockwise, GpuGraphicsPipelineCullMode.Front, "clockwise is the front, which isn't drawn"),
        (GpuGraphicsPipelineFrontFace.Clockwise, GpuGraphicsPipelineCullMode.Back, "clockwise is the front, the back isn't drawn")
    ];

    private readonly GpuGraphicsPipeline?[] _pipelines = new GpuGraphicsPipeline?[Modes.Length];
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuDataBuffer? _vertexBuffer;
    private int _mode;

    public override string Status => $"{Modes[_mode].Name} (Left and Right)";

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            return false;
        }

        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = _fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(Window.Swapchain!);
        pipelineOptions.SetVertexAttributes<VertexPositionColor>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionColor>();
        for (var i = 0; i < Modes.Length; i++)
        {
            pipelineOptions.RasterizerState.FrontFace = Modes[i].FrontFace;
            pipelineOptions.RasterizerState.CullMode = Modes[i].CullMode;
            if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipelines[i]))
            {
                return false;
            }
        }

        ReadOnlySpan<VertexPositionColor> vertices =
        [
            // Counter-clockwise: bottom left, bottom right, top
            new(new Vector3(-1, -1, 0), Rgba8U.Red),
            new(new Vector3(1, -1, 0), Rgba8U.Lime),
            new(new Vector3(0, 1, 0), Rgba8U.Blue),

            // Clockwise: top, bottom right, bottom left
            new(new Vector3(0, 1, 0), Rgba8U.Red),
            new(new Vector3(1, -1, 0), Rgba8U.Lime),
            new(new Vector3(-1, -1, 0), Rgba8U.Blue)
        ];
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _mode = (_mode + Modes.Length - 1) % Modes.Length;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _mode = (_mode + 1) % Modes.Length;
        }
    }

    public override void OnDraw()
    {
        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            // The window is minimized, for example: nothing to draw into this frame
            commandBuffer.Submit();
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipelines[_mode]);
        renderPass.BindVertexBuffer(_vertexBuffer);

        // The counter-clockwise triangle in the left half of the window, and the clockwise one in the right half
        var viewport = new GpuViewport { Width = swapchainTexture.Width / 2f, Height = swapchainTexture.Height, MaxDepth = 1 };
        renderPass.SetViewport(viewport);
        renderPass.DrawPrimitives(3, 1, 0, 0);
        viewport.X = viewport.Width;
        renderPass.SetViewport(viewport);
        renderPass.DrawPrimitives(3, 1, 3, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        foreach (var pipeline in _pipelines)
        {
            pipeline?.Dispose();
        }

        _vertexBuffer?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
