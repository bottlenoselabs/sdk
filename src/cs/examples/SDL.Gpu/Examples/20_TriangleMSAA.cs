// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class TriangleMSAA(Game game) : GpuExample(game)
{
    private const int TextureWidth = 640;
    private const int TextureHeight = 480;

    private static readonly int[] AllSamplesCounts = [1, 2, 4, 8];

    private readonly List<int> _samplesCounts = [];
    private readonly GpuGraphicsPipeline?[] _pipelines = new GpuGraphicsPipeline?[AllSamplesCounts.Length];
    private readonly GpuTexture?[] _textures = new GpuTexture?[AllSamplesCounts.Length];
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuTexture? _resolveTexture;
    private int _index;

    public override string Status => $"samples per pixel: {_samplesCounts[_index]} (Left and Right)";

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            return false;
        }

        foreach (var samplesCount in AllSamplesCounts)
        {
            if (!Device.IsSamplesCountSupported(Window.Swapchain!.TextureFormat, samplesCount))
            {
                continue;
            }

            var index = _samplesCounts.Count;
            _samplesCounts.Add(samplesCount);
            if (!TryCreatePipeline(samplesCount, out _pipelines[index]) || !TryCreateTexture(samplesCount, out _textures[index]))
            {
                return false;
            }
        }

        return TryCreateTexture(1, out _resolveTexture);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _index = (_index + _samplesCounts.Count - 1) % _samplesCounts.Count;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _index = (_index + 1) % _samplesCounts.Count;
        }
    }

    public override void OnDraw()
    {
        if (_pipelines[_index] is not { } pipeline)
        {
            return;
        }

        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        var texture = _textures[_index]!;
        var isResolved = _samplesCounts[_index] > 1;
        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = texture,
            ClearColor = Rgba32F.White,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = isResolved ? GpuRenderTargetStoreOp.MultiSampleResolve : GpuRenderTargetStoreOp.Store,
            ResolveTexture = isResolved ? _resolveTexture : null
        });
        renderPass.BindPipeline(pipeline);
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();

        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = isResolved ? _resolveTexture! : texture,
                Bounds = new Rectangle { X = TextureWidth / 4, Width = TextureWidth / 2, Height = TextureHeight / 2 }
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
        for (var i = 0; i < AllSamplesCounts.Length; i++)
        {
            _pipelines[i]?.Dispose();
            _textures[i]?.Dispose();
        }

        _resolveTexture?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private bool TryCreatePipeline(int samplesCount, [NotNullWhen(true)] out GpuGraphicsPipeline? pipeline)
    {
        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = _fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList,
            SamplesCount = samplesCount
        };
        pipelineOptions.SetRenderTargetColor(Window.Swapchain!);
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out pipeline);
    }

    private bool TryCreateTexture(int samplesCount, [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = Window.Swapchain!.TextureFormat,
            Usage = samplesCount == 1 ? GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler : GpuTextureUsages.ColorRenderTarget,
            Width = TextureWidth,
            Height = TextureHeight,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1,
            SamplesCount = samplesCount
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }
}
