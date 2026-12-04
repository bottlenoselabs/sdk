// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/Bloom.c of SDL_gpu_examples: see README.md
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.SDL;
using static bottlenoselabs.SDL.Interop;

namespace Gpu.Examples;

/// <summary>
///     Makes a glow around everything that's brighter than white. It draws the picture to smaller and smaller textures, then back to the larger
///     ones with a blur, and mixes a bit of that with the picture.
/// </summary>
internal sealed class Bloom(Game game) : Example(game)
{
    // More than 0 to 1 for each color, and shaders can sample and blend it on all GPUs
    private const GpuTextureFormat Format = GpuTextureFormat.R16G16B16A16_FLOAT;

    // The first has half the width and height of the picture, the next half of that, and so on
    private readonly GpuTexture?[] _smallerTextures = new GpuTexture?[5];
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _downsampleShader;
    private GpuGraphicsShader? _upsampleShader;
    private GpuGraphicsShader? _mixShader;
    private GpuGraphicsPipeline? _downsamplePipeline;
    private GpuGraphicsPipeline? _upsamplePipeline;
    private GpuGraphicsPipeline? _mixPipeline;
    private GpuTexture? _picture;
    private GpuTexture? _result;
    private GpuSampler? _sampler;
    private int _radius = 4;
    private int _weight = 10;

    // In texture coordinates, so it's the same part of the picture in textures of all sizes
    private float Radius => _radius / 100f;

    // How much of the result is the glow
    private float Weight => _weight / 1000f;

    public override string Status => $"radius {Radius:0.00} (Left and Right), weight {Weight:0.000} (Down and Up)";

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/BloomDownsample", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/BloomDownsample", GpuGraphicsShaderStage.Fragment, out _downsampleShader) ||
            !Device.TryLoadGraphicsShader("Shaders/BloomUpsample", GpuGraphicsShaderStage.Fragment, out _upsampleShader) ||
            !Device.TryLoadGraphicsShader("Shaders/BloomMix", GpuGraphicsShaderStage.Fragment, out _mixShader))
        {
            return false;
        }

        // Only upsampling adds to what's there already
        if (!TryCreatePipeline(_downsampleShader, isAdding: false, out _downsamplePipeline) ||
            !TryCreatePipeline(_upsampleShader, isAdding: true, out _upsamplePipeline) ||
            !TryCreatePipeline(_mixShader, isAdding: false, out _mixPipeline))
        {
            return false;
        }

        // A photo of a church, whose windows are much brighter than white. A game would draw its world instead
        var image = HdrImage.Read(File.ReadAllBytes(Game.Assets.GetFullPath("Images/memorial.hdr")));
        var (width, height) = (image.Width, image.Height);
        _ = Window.TrySetSize(width, height);
        for (var i = 0; i < _smallerTextures.Length; i++)
        {
            if (!TryCreateTexture(width >> (i + 1), height >> (i + 1), out _smallerTextures[i]))
            {
                return false;
            }
        }

        using var samplerOptions = new GpuSamplerOptions
        {
            MinificationFilterMode = GpuSamplerFilterMode.Linear,
            MagnificationFilterMode = GpuSamplerFilterMode.Linear,
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge
        };
        return Device.TryCreateSampler(samplerOptions, out _sampler) &&
               TryCreateTexture(width, height, out _result) &&
               TryCreateTexture(width, height, out _picture) &&
               TryUploadPicture(image, _picture);
    }

    public override void OnKeyDown(KeyboardKey key)
    {
        if (key == KeyboardKey.Left)
        {
            _radius = Math.Max(_radius - 1, 1);
        }
        else if (key == KeyboardKey.Right)
        {
            _radius++;
        }
        else if (key == KeyboardKey.Down)
        {
            _weight = Math.Max(_weight - 1, 0);
        }
        else if (key == KeyboardKey.Up)
        {
            _weight++;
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

        // To smaller and smaller textures
        var source = _picture!;
        foreach (var smallerTexture in _smallerTextures)
        {
            commandBuffer.PushFragmentShaderUniformData(new Vector2(source.Width, source.Height));
            DrawTexture(commandBuffer, _downsamplePipeline!, smallerTexture!, source);
            source = smallerTexture!;
        }

        // And back: each is blurred, and added to the next larger one
        commandBuffer.PushFragmentShaderUniformData(Radius);
        for (var i = _smallerTextures.Length - 1; i > 0; i--)
        {
            DrawTexture(commandBuffer, _upsamplePipeline!, _smallerTextures[i - 1]!, _smallerTextures[i]!, GpuRenderTargetLoadOperation.Load);
        }

        commandBuffer.PushFragmentShaderUniformData(Weight);
        DrawTexture(commandBuffer, _mixPipeline!, _result!, _picture!);

        // Everything brighter than white is white now. A game would use tone mapping here, which keeps more of the colors
        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = _result!,
                Bounds = new Rectangle { Width = _result!.Width, Height = _result.Height }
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
        // For the other examples
        _ = Window.TrySetSize(640, 480);
        foreach (var smallerTexture in _smallerTextures)
        {
            smallerTexture?.Dispose();
        }

        _picture?.Dispose();
        _result?.Dispose();
        _sampler?.Dispose();
        _downsamplePipeline?.Dispose();
        _upsamplePipeline?.Dispose();
        _mixPipeline?.Dispose();
        _vertexShader?.Dispose();
        _downsampleShader?.Dispose();
        _upsampleShader?.Dispose();
        _mixShader?.Dispose();
    }

    // Draws one texture over all of another one
    private void DrawTexture(
        GpuCommandBuffer commandBuffer,
        GpuGraphicsPipeline pipeline,
        GpuTexture destination,
        GpuTexture source,
        GpuRenderTargetLoadOperation loadOperation = GpuRenderTargetLoadOperation.DontCare)
    {
        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = destination,
            LoadOperation = loadOperation,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(pipeline);
        renderPass.BindFragmentSampler(source, _sampler);
        if (pipeline == _mixPipeline)
        {
            renderPass.BindFragmentSampler(_smallerTextures[0], _sampler, 1);
        }

        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
    }

    private bool TryCreatePipeline(
        GpuGraphicsShader fragmentShader,
        bool isAdding,
        [NotNullWhen(true)] out GpuGraphicsPipeline? pipeline)
    {
        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(Format);
        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = isAdding;
        blendState.SourceColorBlendFactor = GpuBlendFactor.One;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.One;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.One;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out pipeline);
    }

    private bool TryCreateTexture(
        int width,
        int height,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = Format,
            Usage = GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }

    private bool TryUploadPicture(HdrImage image, GpuTexture picture)
    {
        var bytes = MemoryMarshal.AsBytes<Half>(image.Values);
        if (!Device.TryCreateUploadTransferBuffer(bytes.Length, out var transferBuffer))
        {
            return false;
        }

        bytes.CopyTo(transferBuffer.MapAsSpan());
        transferBuffer.Unmap();

        var commandBuffer = Device.GetCommandBuffer();
        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToTexture(transferBuffer, 0, picture, image.Width, image.Height);
        copyPass.End();
        commandBuffer.Submit();
        transferBuffer.Dispose();
        return true;
    }
}
