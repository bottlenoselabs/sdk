// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/ComputeSampler.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Reads an image in a compute shader, with each kind of sampler, and writes it to a larger texture.
/// </summary>
internal sealed class ComputeSampler(Game game) : GpuExample(game)
{
    private const int TextureWidth = 640;
    private const int TextureHeight = 480;

    // Of the shader, in each direction. The texture's size is a multiple of it, so there's a thread for each pixel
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
        return Device.TryLoadComputeShader("Shaders/ComputeSampler", out _shader) &&
               Device.TryCreateTexture(textureOptions, out _result) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _image) &&
               _samplers.TryCreate(Device);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        _samplers.OnKeyDown(e.Key);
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

        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            TextureWriteBindings = [new() { Texture = _result!, IsCycled = true }]
        });
        computePass.BindShader(_shader!);
        computePass.BindSampler(_image!, _samplers.Current);
        commandBuffer.PushComputeShaderUniformData(new Vector2(_image!.Width, _image.Height));
        computePass.Dispatch(TextureWidth / ThreadsPerGroup, TextureHeight / ThreadsPerGroup, 1);
        computePass.End();

        // Copies the texture to the window, without a pipeline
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
