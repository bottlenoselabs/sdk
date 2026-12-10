// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class ComputeUniforms(Game game) : GpuExample(game)
{
    private const int TextureWidth = 640;
    private const int TextureHeight = 480;

    private const int ThreadsPerGroup = 8;

    private GpuComputeShader? _shader;
    private GpuTexture? _texture;
    private TimeSpan _time;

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
        return Device.LoadComputeShader("Shaders/ComputeUniforms").TryGetValue(out _shader) &&
               Device.CreateTexture(textureOptions).TryGetValue(out _texture);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime;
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
            TextureWriteBindings = [new() { Texture = _texture!, IsCycled = true }]
        });
        computePass.BindShader(_shader!);
        commandBuffer.PushComputeShaderUniformData(new GradientUniforms(new Vector2(TextureWidth, TextureHeight), (float)_time.TotalSeconds));
        computePass.Dispatch(TextureWidth / ThreadsPerGroup, TextureHeight / ThreadsPerGroup, 1);
        computePass.End();

        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = _texture!,
                Bounds = new Rectangle { Width = TextureWidth, Height = TextureHeight }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = swapchainTexture,
                Bounds = new Rectangle { Width = swapchainTexture.Width, Height = swapchainTexture.Height }
            },
            LoadOperation = GpuRenderTargetLoadOperation.DontCare,
            FilterMode = GpuSamplerFilterMode.Linear
        });
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
        _shader?.Dispose();
    }
}
