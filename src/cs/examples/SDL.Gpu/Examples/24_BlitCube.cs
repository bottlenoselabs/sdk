// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class BlitCube(Game game) : GpuExample(game)
{
    private static readonly string[] Images =
    [
        "Images/cube0.bmp",
        "Images/cube1.bmp",
        "Images/cube2.bmp",
        "Images/cube3.bmp",
        "Images/cube4.bmp",
        "Images/cube5.bmp"
    ];

    private readonly Cube _cube = new();
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuTexture? _sourceTexture;
    private GpuTexture? _destinationTexture;
    private GpuSampler? _sampler;
    private Vector3 _cameraPosition = new(0, 0, 4);

    public override string Status => _cameraPosition.Z > 0 ? "to negative Z (Left and Right)" : "to positive Z (Left and Right)";

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/Skybox", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/Skybox", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            return false;
        }

        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return _cube.TryCreate(Device) &&
               Game.TryLoadTexture(GpuTextureType.Cube, Images, out _sourceTexture) &&
               Device.CreateSampler(samplerOptions).TryGetValue(out _sampler) &&
               TryCopy(_sourceTexture);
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
        if (_pipeline == null || _destinationTexture == null || _sampler == null)
        {
            return;
        }

        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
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
        renderPass.BindFragmentSampler(_destinationTexture, _sampler);
        _cube.Draw(renderPass);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _cube.Dispose();
        _pipeline?.Dispose();
        _sourceTexture?.Dispose();
        _destinationTexture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private bool TryCopy(GpuTexture source)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.Cube,
            Format = source.Format,
            Usage = GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget,
            Width = source.Width,
            Height = source.Height,
            LayersCountOrDepth = Images.Length,
            MipmapLevelsCount = 1
        };
        if (!Device.CreateTexture(textureOptions).TryGetValue(out _destinationTexture))
        {
            return false;
        }

        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        for (var side = 0; side < Images.Length; side++)
        {
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = source,
                    LayerOrDepthPlane = side,
                    Bounds = new Rectangle { Width = source.Width, Height = source.Height }
                },
                Destination = new GpuBlitInfoTextureRegion
                {
                    Texture = _destinationTexture,
                    LayerOrDepthPlane = side,
                    Bounds = new Rectangle { Width = source.Width, Height = source.Height }
                },
                LoadOperation = GpuRenderTargetLoadOperation.DontCare,
                FilterMode = GpuSamplerFilterMode.Linear
            });
        }

        commandBuffer.Submit();
        return true;
    }
}
