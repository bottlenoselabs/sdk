// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

internal sealed class Bloom(Game game) : GpuExample(game)
{
    private const GpuTextureFormat Format = GpuTextureFormat.R16G16B16A16_FLOAT;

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

    private float Radius => _radius / 100f;

    private float Weight => _weight / 1000f;

    public override string Status => $"radius {Radius:0.00} (Left and Right), weight {Weight:0.000} (Down and Up)";

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/BloomDownsample", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/BloomDownsample", GpuGraphicsShaderStage.Fragment).TryGetValue(out _downsampleShader) ||
            !Device.LoadGraphicsShader("Shaders/BloomUpsample", GpuGraphicsShaderStage.Fragment).TryGetValue(out _upsampleShader) ||
            !Device.LoadGraphicsShader("Shaders/BloomMix", GpuGraphicsShaderStage.Fragment).TryGetValue(out _mixShader))
        {
            return false;
        }

        if (!TryCreatePipeline(_downsampleShader, isAdding: false, out _downsamplePipeline) ||
            !TryCreatePipeline(_upsampleShader, isAdding: true, out _upsamplePipeline) ||
            !TryCreatePipeline(_mixShader, isAdding: false, out _mixPipeline))
        {
            return false;
        }

        if (!Game.TryLoadHdrTexture("Images/memorial.hdr", out _picture))
        {
            return false;
        }

        var (width, height) = (_picture.Width, _picture.Height);
        _ = Window.SetSize(width, height);
        for (var i = 0; i < _smallerTextures.Length; i++)
        {
            if (!CreateTexture(width >> (i + 1), height >> (i + 1)).TryGetValue(out _smallerTextures[i]))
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
        return Device.CreateSampler(samplerOptions).TryGetValue(out _sampler) &&
               CreateTexture(width, height).TryGetValue(out _result);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _radius = Math.Max(_radius - 1, 1);
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _radius++;
        }
        else if (e.Key == KeyboardKey.Down)
        {
            _weight = Math.Max(_weight - 1, 0);
        }
        else if (e.Key == KeyboardKey.Up)
        {
            _weight++;
        }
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

        var source = _picture!;
        foreach (var smallerTexture in _smallerTextures)
        {
            commandBuffer.PushFragmentShaderUniformData(new Vector2(source.Width, source.Height));
            DrawTexture(commandBuffer, _downsamplePipeline!, smallerTexture!, source);
            source = smallerTexture!;
        }

        commandBuffer.PushFragmentShaderUniformData(Radius);
        for (var i = _smallerTextures.Length - 1; i > 0; i--)
        {
            DrawTexture(commandBuffer, _upsamplePipeline!, _smallerTextures[i - 1]!, _smallerTextures[i]!, GpuRenderTargetLoadOperation.Load);
        }

        commandBuffer.PushFragmentShaderUniformData(Weight);
        DrawTexture(commandBuffer, _mixPipeline!, _result!, _picture!);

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
        _ = Window.SetSize(640, 480);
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

    private void DrawTexture(
        GpuCommandBuffer commandBuffer,
        GpuGraphicsPipeline pipeline,
        GpuTexture destination,
        GpuTexture source,
        GpuRenderTargetLoadOperation loadOperation = GpuRenderTargetLoadOperation.DontCare)
    {
        if (_sampler == null || _smallerTextures[0] is not { } smallestTexture)
        {
            return;
        }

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
            renderPass.BindFragmentSampler(smallestTexture, _sampler, 1);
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
        return Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out pipeline);
    }

    private Result<GpuTexture> CreateTexture(
        int width,
        int height)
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
        return Device.CreateTexture(textureOptions);
    }
}
