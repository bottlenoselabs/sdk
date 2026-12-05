// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/DepthSampler.c of SDL_gpu_examples: see README.md
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws a cube with few pixels, so they stand out, and then outlines where the depth of the pixels changes a lot.
/// </summary>
internal sealed class DepthSampler(Game game) : GpuExample(game)
{
    // All GPUs can draw and read this one
    private const GpuTextureFormat DepthFormat = GpuTextureFormat.D16_UNORM;

    // From the camera. Nothing nearer or further is drawn
    private const float NearPlane = 20;
    private const float FarPlane = 60;

    private readonly Cube _cube = new();
    private GpuGraphicsShader? _sceneVertexShader;
    private GpuGraphicsShader? _sceneFragmentShader;
    private GpuGraphicsShader? _outlineVertexShader;
    private GpuGraphicsShader? _outlineFragmentShader;
    private GpuGraphicsPipeline? _scenePipeline;
    private GpuGraphicsPipeline? _outlinePipeline;
    private GpuTexture? _colorTexture;
    private GpuTexture? _depthTexture;
    private GpuSampler? _sampler;
    private TimeSpan _time;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/LinearDepth", GpuGraphicsShaderStage.Vertex, out _sceneVertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/LinearDepth", GpuGraphicsShaderStage.Fragment, out _sceneFragmentShader) ||
            !Device.TryLoadGraphicsShader("Shaders/DepthOutline", GpuGraphicsShaderStage.Vertex, out _outlineVertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/DepthOutline", GpuGraphicsShaderStage.Fragment, out _outlineFragmentShader))
        {
            return false;
        }

        using var samplerOptions = new GpuSamplerOptions();
        return TryCreateScenePipeline() &&
               TryCreateOutlinePipeline() &&
               TryCreateTexture(GpuTextureFormat.R8G8B8A8_UNORM, GpuTextureUsages.ColorRenderTarget, out _colorTexture) &&
               TryCreateTexture(DepthFormat, GpuTextureUsages.DepthStencilRenderTarget, out _depthTexture) &&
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

        DrawScene(commandBuffer);
        DrawOutline(commandBuffer, swapchainTexture);
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _cube.Dispose();
        _scenePipeline?.Dispose();
        _outlinePipeline?.Dispose();
        _colorTexture?.Dispose();
        _depthTexture?.Dispose();
        _sampler?.Dispose();
        _sceneVertexShader?.Dispose();
        _sceneFragmentShader?.Dispose();
        _outlineVertexShader?.Dispose();
        _outlineFragmentShader?.Dispose();
    }

    // The camera goes around the cube
    private void DrawScene(GpuCommandBuffer commandBuffer)
    {
        const float fieldOfView = 75 * MathF.PI / 180;
        var aspectRatio = _colorTexture!.Width / (float)_colorTexture.Height;
        var time = (float)_time.TotalSeconds;
        var cameraPosition = new Vector3(MathF.Cos(time), 1, MathF.Sin(time)) * 30;
        var view = Matrix4x4.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspectRatio, NearPlane, FarPlane);
        commandBuffer.PushVertexShaderUniformData(view * projection);
        commandBuffer.PushFragmentShaderUniformData(new Vector2(NearPlane, FarPlane));

        // Both textures are kept, for the outline
        var depthTarget = new GpuRenderTargetInfoDepthStencil
        {
            Texture = _depthTexture,
            ClearDepth = 1,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store,
            StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
            StencilStoreOp = GpuRenderTargetStoreOp.DontCare,
            IsTextureCycled = true
        };
        var renderPass = commandBuffer.BeginRenderPass(depthTarget, new GpuRenderTargetInfoColor
        {
            Texture = _colorTexture,
            ClearColor = Rgba32F.TransparentBlack,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_scenePipeline);
        _cube.Draw(renderPass);
        renderPass.End();
    }

    private void DrawOutline(GpuCommandBuffer commandBuffer, GpuTexture swapchainTexture)
    {
        commandBuffer.PushFragmentShaderUniformData(new Vector2(_depthTexture!.Width, _depthTexture.Height));
        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = new Rgba32F(0.2f, 0.5f, 0.4f, 1),
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_outlinePipeline);
        renderPass.BindFragmentSampler(_colorTexture, _sampler);
        renderPass.BindFragmentSampler(_depthTexture, _sampler, 1);
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
    }

    private bool TryCreateScenePipeline()
    {
        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _sceneVertexShader,
            FragmentShader = _sceneFragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(GpuTextureFormat.R8G8B8A8_UNORM);
        pipelineOptions.SetVertexAttributes<VertexPositionColor>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionColor>();
        pipelineOptions.IsEnabledDepthStencilRenderTarget = true;
        pipelineOptions.DepthStencilRenderTargetFormat = DepthFormat;

        // Only what's nearer than what was drawn before
        pipelineOptions.DepthStencilState.IsEnabledDepthTest = true;
        pipelineOptions.DepthStencilState.IsEnabledDepthWrite = true;
        pipelineOptions.DepthStencilState.CompareOp = GpuCompareOp.Less;
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out _scenePipeline);
    }

    private bool TryCreateOutlinePipeline()
    {
        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _outlineVertexShader,
            FragmentShader = _outlineFragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(Window.Swapchain!);

        // Where the scene has nothing, the window's color stays
        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.One;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out _outlinePipeline);
    }

    // A quarter of the window's width and height
    private bool TryCreateTexture(
        GpuTextureFormat format,
        GpuTextureUsages usage,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = usage | GpuTextureUsages.Sampler,
            Width = Window.SizeInPixels.Width / 4,
            Height = Window.SizeInPixels.Height / 4,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }
}
