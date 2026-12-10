// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class ComputeSampler(Game game) : GpuExample(game)
{
    private const int TextureWidth = 640;
    private const int TextureHeight = 480;

    private const int ThreadsPerGroup = 8;

    private readonly Samplers _samplers = new();
    private GpuComputeShader? _shader;
    private GpuTexture? _image;
    private GpuTexture? _result;

    public override string Status => _samplers.Status;

    public override bool TryStart()
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.ComputeStorageWrite | GpuTextureUsages.Sampler,
            Width = TextureWidth,
            Height = TextureHeight,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.LoadComputeShader("Shaders/ComputeSampler").TryGetValue(out _shader) &&
               Device.CreateTexture(textureOptions).TryGetValue(out _result) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _image) &&
               _samplers.TryCreate(Device);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        _samplers.OnKeyDown(e.Key);
    }

    public override void OnDraw()
    {
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            TextureWriteBindings = [new() { Texture = _result!, IsCycled = true }]
        });
        computePass.BindShader(_shader!);
        computePass.BindSampler(_image!, _samplers.Current);
        commandBuffer.PushComputeShaderUniformData(new Vector2(_image!.Width, _image.Height));
        computePass.Dispatch(TextureWidth / ThreadsPerGroup, TextureHeight / ThreadsPerGroup, 1);
        computePass.End();

        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = _result!,
                Bounds = new Rectangle { Width = TextureWidth, Height = TextureHeight }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = swapchainTexture,
                Bounds = new Rectangle { Width = swapchainTexture.Width, Height = swapchainTexture.Height }
            },
            LoadOperation = GpuRenderTargetLoadOperation.DontCare,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _samplers.Dispose();
        _image?.Dispose();
        _result?.Dispose();
        _shader?.Dispose();
    }
}
