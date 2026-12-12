// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class ModelImage : IDisposable
{
    private const GpuTextureFormat ColorFormat = GpuTextureFormat.R8G8B8A8_UNORM;

    private static readonly DirectionalLight Sun = new(new Rgba32F(1, 0.9375f, 0.8125f, 1), 1.6f);
    private static readonly Vector3 DirectionToSun = Vector3.Normalize(new Vector3(0.5f, 0.8f, 0.6f));
    private static readonly Matrix4x4 SunWorld = Matrix4x4.CreateWorld(Vector3.Zero, -DirectionToSun, Vector3.UnitY);

    private readonly GpuDevice _device;
    private readonly ModelRenderer _renderer;
    private GpuTexture? _texture;
    private GpuTexture? _depthTexture;

    private ModelImage(GpuDevice device, ModelRenderer renderer)
    {
        _device = device;
        _renderer = renderer;
    }

    public GpuTexture? Texture => _texture;

    public static Result<ModelImage> Create(GpuDevice device)
    {
        var rendererResult = ModelRenderer.Create(device, ColorFormat, device.SupportedDepthStencilTargetFormat);
        return rendererResult.TryGetValue(out var renderer) ? new ModelImage(device, renderer) : rendererResult.Error;
    }

    public Result Resize(int width, int height)
    {
        if (Texture != null && _depthTexture != null && Texture.Width == width && Texture.Height == height)
        {
            return Result.Success;
        }

        _texture?.Dispose();
        _depthTexture?.Dispose();
        _texture = null;
        _depthTexture = null;
        var textureResult = CreateTexture(ColorFormat, GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler, width, height);
        if (!textureResult.TryGetValue(out _texture))
        {
            return textureResult.Error;
        }

        var depthTextureResult = CreateTexture(_device.SupportedDepthStencilTargetFormat, GpuTextureUsages.DepthStencilRenderTarget, width, height);
        return depthTextureResult.TryGetValue(out _depthTexture) ? Result.Success : depthTextureResult.Error;
    }

    public void Draw(
        GpuCommandBuffer commandBuffer,
        GpuModel model,
        GpuModelPose pose,
        OrbitCamera camera)
    {
        if (Texture == null || _depthTexture == null)
        {
            return;
        }

        _renderer.Add(Sun, SunWorld);
        _renderer.Add(pose, Matrix4x4.Identity);
        if (_renderer.Upload(commandBuffer).IsError)
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(
            new GpuRenderTargetInfoDepthStencil
            {
                Texture = _depthTexture,
                ClearDepth = 1,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.DontCare,
                StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
                StencilStoreOp = GpuRenderTargetStoreOp.DontCare,
                IsTextureCycled = true
            },
            new GpuRenderTargetInfoColor
            {
                Texture = Texture,
                ClearColor = new Rgba32F(0.2f, 0.21f, 0.23f, 1),
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store,
                IsTextureCycled = true
            });

        var aspectRatio = (float)Texture.Width / Texture.Height;
        var camera3D = camera.GetCamera(model.BoundsMin, model.BoundsMax, aspectRatio, out var cameraWorld);
        _renderer.Draw(renderPass, Texture, camera3D, cameraWorld);
        renderPass.End();
    }

    public void Dispose()
    {
        _depthTexture?.Dispose();
        _texture?.Dispose();
        _renderer.Dispose();
    }

    private Result<GpuTexture> CreateTexture(
        GpuTextureFormat format,
        GpuTextureUsages usages,
        int width,
        int height)
    {
        using var options = new GpuTextureOptions
        {
            Name = "Editor model",
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = usages,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return _device.CreateTexture(options);
    }
}
