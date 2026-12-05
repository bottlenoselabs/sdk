// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/DepthArray.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws only the depth of a cube, into the two layers of a texture, and shows it: the nearer, the darker. Shadows need depth like this.
/// </summary>
internal sealed class DepthArray(Game game) : GpuExample(game)
{
    // All GPUs can draw and read this one
    private const GpuTextureFormat DepthFormat = GpuTextureFormat.D16_UNORM;

    // From the camera. Nothing nearer or further is drawn
    private const float NearPlane = 20;
    private const float FarPlane = 60;

    private const int LayerCount = 2;

    private readonly Cube _cube = new();
    private GpuGraphicsShader? _depthVertexShader;
    private GpuGraphicsShader? _depthFragmentShader;
    private GpuGraphicsShader? _showVertexShader;
    private GpuGraphicsShader? _showFragmentShader;
    private GpuGraphicsPipeline? _depthPipeline;
    private GpuGraphicsPipeline? _showPipeline;
    private GpuTexture? _depthTexture;
    private GpuSampler? _sampler;
    private TimeSpan _time;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/DepthOnly", GpuGraphicsShaderStage.Vertex, out _depthVertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/DepthOnly", GpuGraphicsShaderStage.Fragment, out _depthFragmentShader) ||
            !Device.TryLoadGraphicsShader("Shaders/DepthArray", GpuGraphicsShaderStage.Vertex, out _showVertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/DepthArray", GpuGraphicsShaderStage.Fragment, out _showFragmentShader))
        {
            return false;
        }

        // Half of the window's width and height
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensionalArray,
            Format = DepthFormat,
            Usage = GpuTextureUsages.Sampler | GpuTextureUsages.DepthStencilRenderTarget,
            Width = Window.SizeInPixels.Width / 2,
            Height = Window.SizeInPixels.Height / 2,
            LayersCountOrDepth = LayerCount,
            MipmapLevelsCount = 1
        };
        using var samplerOptions = new GpuSamplerOptions();
        return TryCreatePipelines() &&
               Device.TryCreateTexture(textureOptions, out _depthTexture) &&
               Device.TryCreateSampler(samplerOptions, out _sampler) &&
               _cube.TryCreate(Device);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime;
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

        // Two cameras that move differently. Each draws to another quarter of its layer
        var time = (float)_time.TotalSeconds;
        var firstCameraPosition = new Vector3(MathF.Cos(time), 1, MathF.Sin(time)) * 30;
        var secondCameraPosition = new Vector3(MathF.Cos(time), 1, MathF.Cos(time)) * 30;
        var (halfWidth, halfHeight) = (_depthTexture!.Width / 2, _depthTexture.Height / 2);
        DrawDepth(commandBuffer, 0, firstCameraPosition, new GpuViewport { Width = halfWidth, Height = halfHeight, MaxDepth = 1 });
        DrawDepth(commandBuffer, 1, secondCameraPosition, new GpuViewport
        {
            X = halfWidth,
            Y = halfHeight,
            Width = halfWidth,
            Height = halfHeight,
            MaxDepth = 1
        });

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_showPipeline);
        renderPass.BindFragmentSampler(_depthTexture, _sampler);
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _cube.Dispose();
        _depthPipeline?.Dispose();
        _showPipeline?.Dispose();
        _depthTexture?.Dispose();
        _sampler?.Dispose();
        _depthVertexShader?.Dispose();
        _depthFragmentShader?.Dispose();
        _showVertexShader?.Dispose();
        _showFragmentShader?.Dispose();
    }

    private void DrawDepth(
        GpuCommandBuffer commandBuffer,
        byte layer,
        Vector3 cameraPosition,
        GpuViewport viewport)
    {
        const float fieldOfView = 75 * MathF.PI / 180;
        var view = Matrix4x4.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, viewport.Width / viewport.Height, NearPlane, FarPlane);
        commandBuffer.PushVertexShaderUniformData(view * projection);

        // Without a color
        var renderPass = commandBuffer.BeginRenderPass(new GpuRenderTargetInfoDepthStencil
        {
            Texture = _depthTexture,
            Layer = layer,
            ClearDepth = 1,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store,
            StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
            StencilStoreOp = GpuRenderTargetStoreOp.DontCare
        });
        renderPass.SetViewport(viewport);
        renderPass.BindPipeline(_depthPipeline);
        _cube.Draw(renderPass);
        renderPass.End();
    }

    private bool TryCreatePipelines()
    {
        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _depthVertexShader,
            FragmentShader = _depthFragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetVertexAttributes<VertexPositionColor>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionColor>();
        pipelineOptions.IsEnabledDepthStencilRenderTarget = true;
        pipelineOptions.DepthStencilRenderTargetFormat = DepthFormat;

        // Only what's nearer than what was drawn before
        pipelineOptions.DepthStencilState.IsEnabledDepthTest = true;
        pipelineOptions.DepthStencilState.IsEnabledDepthWrite = true;
        pipelineOptions.DepthStencilState.CompareOp = GpuCompareOp.Less;

        using var showPipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _showVertexShader,
            FragmentShader = _showFragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        showPipelineOptions.SetRenderTargetColor(Window.Swapchain!);
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out _depthPipeline) &&
               Device.TryCreateGraphicsPipeline(showPipelineOptions, out _showPipeline);
    }
}
