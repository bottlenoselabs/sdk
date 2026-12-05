// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/Cubemap.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws the inside of a cube with a texture that has its six sides, each with one color.
/// </summary>
internal sealed class Cubemap(Game game) : GpuExample(game)
{
    // The sides at positive X, negative X, positive Y, negative Y, positive Z and negative Z
    private static readonly Rgba32F[] SideColors = [Rgba32F.Red, Rgba32F.Lime, Rgba32F.Blue, Rgba32F.Yellow, Rgba32F.Magenta, Rgba32F.Cyan];

    private readonly Cube _cube = new();
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuTexture? _texture;
    private GpuSampler? _sampler;
    private Vector3 _cameraPosition = new(0, 0, 4);

    public override string Status => _cameraPosition.Z > 0 ? "to negative Z (Left and Right)" : "to positive Z (Left and Right)";

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/Skybox", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/Skybox", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            return false;
        }

        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.Cube,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler,
            Width = 64,
            Height = 64,
            LayersCountOrDepth = SideColors.Length,
            MipmapLevelsCount = 1
        };
        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        if (!_cube.TryCreate(Device) ||
            !Device.TryCreateTexture(textureOptions, out _texture) ||
            !Device.TryCreateSampler(samplerOptions, out _sampler))
        {
            return false;
        }

        var commandBuffer = Device.GetCommandBuffer();
        for (var side = 0; side < SideColors.Length; side++)
        {
            // Nothing is drawn: it only fills the side
            var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
            {
                Texture = _texture,
                LayerOrDepthPlane = side,
                ClearColor = SideColors[side],
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store
            });
            renderPass.End();
        }

        commandBuffer.Submit();
        return true;
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key is KeyboardKey.Left or KeyboardKey.Right)
        {
            _cameraPosition = -_cameraPosition;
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

        const float fieldOfView = 75 * MathF.PI / 180;
        var view = Matrix4x4.CreateLookAt(_cameraPosition, Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, 640f / 480, 0.01f, 100);
        commandBuffer.PushVertexShaderUniformData(view * projection);

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.BindFragmentSampler(_texture, _sampler);
        _cube.Draw(renderPass);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _cube.Dispose();
        _pipeline?.Dispose();
        _texture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
