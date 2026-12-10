// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine.Text;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

public sealed partial class GameUI
{
    private readonly List<int> _drawOrder = [];
    private readonly List<UIBatch> _batches = [];
    private UIVertex[] _vertices = [];
    private TextRenderer? _depthTestedTextRenderer;
    private TextRenderer? _overlayTextRenderer;
    private GpuGraphicsPipeline? _depthTestedPipeline;
    private GpuGraphicsPipeline? _overlayPipeline;
    private GpuSampler? _sampler;
    private GpuTexture? _whiteTexture;
    private GpuDataBuffer? _vertexBuffer;
    private GpuTransferBuffer? _transferBuffer;
    private int _vertexCapacity;
    private bool _isUploaded;

    public Result Upload(GpuCommandBuffer commandBuffer)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("GameUI.Upload is for a UI that isn't disposed, and this one was disposed.");
            }

            return new Error(ErrorCode.Disposed, "The UI is disposed.");
        }

        if (_isFrameBegun)
        {
            EndFrame();
        }

        var vertexCount = _boxes.Count * 6;
        if (_vertices.Length < vertexCount)
        {
            Array.Resize(ref _vertices, Math.Max(vertexCount + (vertexCount / 2), 6 * 256));
        }

        WriteVerticesAndTexts();
        _isUploaded = true;
        if (vertexCount > 0)
        {
            var growResult = GrowBuffers(vertexCount);
            if (growResult.IsError)
            {
                return growResult;
            }

            var destination = MemoryMarshal.Cast<byte, UIVertex>(_transferBuffer!.MapAsSpan(true));
            _vertices.AsSpan(0, vertexCount).CopyTo(destination);
            _transferBuffer.Unmap();
            using var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToDataBuffer(_transferBuffer, 0, _vertexBuffer!, 0, vertexCount * Unsafe.SizeOf<UIVertex>(), true);
            copyPass.End();
        }

        var textResult = _depthTestedTextRenderer!.Upload(commandBuffer);
        return textResult.IsError ? textResult : _overlayTextRenderer!.Upload(commandBuffer);
    }

    public void Draw(GpuRenderPass renderPass)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("GameUI.Draw is for a UI that isn't disposed, and this one was disposed.");
            return;
        }

        if (!_isUploaded || _vertexBuffer == null || _depthTestedPipeline == null || _overlayPipeline == null)
        {
            return;
        }

        foreach (var panelIndex in _drawOrder)
        {
            var panel = _panels[panelIndex];
            var placement = panel.Placement;
            if (panel.BatchCount > 0)
            {
                renderPass.BindPipeline(placement.IsDepthTested ? _depthTestedPipeline : _overlayPipeline);
                renderPass.BindVertexBuffer(_vertexBuffer);
                renderPass.CommandBuffer.PushVertexShaderUniformData(new UIVertexUniforms(placement.Transform * placement.ViewProjection));
                for (var i = panel.FirstBatch; i < panel.FirstBatch + panel.BatchCount; i++)
                {
                    var batch = _batches[i];
                    renderPass.BindFragmentSampler(batch.Texture, _sampler!);
                    renderPass.DrawPrimitives(batch.VertexCount, 1, batch.FirstVertex, 0);
                }
            }

            var textRenderer = placement.IsDepthTested ? _depthTestedTextRenderer! : _overlayTextRenderer!;
            textRenderer.Draw(renderPass, placement.ViewProjection, panel.FirstText, panel.TextCount);
        }
    }

    private void SortPanels()
    {
        _drawOrder.Clear();
        for (var i = 0; i < _panels.Count; i++)
        {
            if (_panels[i].Placement.IsDepthTested)
            {
                _drawOrder.Add(i);
            }
        }

        for (var i = 0; i < _panels.Count; i++)
        {
            if (!_panels[i].Placement.IsDepthTested)
            {
                _drawOrder.Add(i);
            }
        }
    }

    private void WriteVerticesAndTexts()
    {
        _batches.Clear();
        var panels = CollectionsMarshal.AsSpan(_panels);
        var vertexCount = 0;
        var depthTestedTextCount = 0;
        var overlayTextCount = 0;
        foreach (var panelIndex in _drawOrder)
        {
            ref var panel = ref panels[panelIndex];
            panel.FirstBatch = _batches.Count;
            for (var i = panel.FirstBox; i < panel.FirstBox + panel.BoxCount; i++)
            {
                var box = _boxes[i];
                var texture = box.Texture ?? _whiteTexture!;
                if (_batches.Count == panel.FirstBatch || _batches[^1].Texture != texture)
                {
                    _batches.Add(new UIBatch(texture, vertexCount, 0));
                }

                WriteVertices(box, panel.Opacity, _vertices.AsSpan(vertexCount, 6));
                vertexCount += 6;
                _batches[^1] = _batches[^1] with { VertexCount = _batches[^1].VertexCount + 6 };
            }

            panel.BatchCount = _batches.Count - panel.FirstBatch;

            var isDepthTested = panel.Placement.IsDepthTested;
            var textRenderer = isDepthTested ? _depthTestedTextRenderer! : _overlayTextRenderer!;
            panel.FirstText = isDepthTested ? depthTestedTextCount : overlayTextCount;
            panel.TextCount = panel.TextItemCount;
            for (var i = panel.FirstTextItem; i < panel.FirstTextItem + panel.TextItemCount; i++)
            {
                var item = _textItems[i];
                var textToPanel = Matrix4x4.CreateTranslation(new Vector3(item.Position, 0));
                var color = item.Color with { A = item.Color.A * panel.Opacity };
                textRenderer.Add(item.Text, textToPanel * panel.Placement.Transform, color);
            }

            if (isDepthTested)
            {
                depthTestedTextCount += panel.TextCount;
            }
            else
            {
                overlayTextCount += panel.TextCount;
            }
        }
    }

    private void WriteVertices(
        in UIBox box,
        float opacity,
        Span<UIVertex> destination)
    {
        var style = box.Style;
        var smallestHalfSize = Math.Min(box.HalfSize.X, box.HalfSize.Y);
        var shape = new Vector4(
            Math.Clamp(style.CornerRadius, 0, smallestHalfSize),
            Math.Clamp(style.CornerCut, 0, smallestHalfSize),
            style.BorderWidth,
            style.Glow);
        var fill = ToShaderColor(style.Fill, opacity);
        var border = ToShaderColor(style.BorderColor, opacity);
        var innerGlowColor = ToShaderColor(style.InnerGlowColor, opacity);
        var rectangleHalfSize = box.HalfSize + new Vector2(1 + style.Glow);
        var corners = new UIBoxCorners(box.Center, box.HalfSize, box.Direction, shape, fill, border, style.InnerGlow, innerGlowColor);

        var topLeft = corners.Create(rectangleHalfSize * new Vector2(-1, -1));
        var topRight = corners.Create(rectangleHalfSize * new Vector2(1, -1));
        var bottomLeft = corners.Create(rectangleHalfSize * new Vector2(-1, 1));
        var bottomRight = corners.Create(rectangleHalfSize);
        destination[0] = topLeft;
        destination[1] = topRight;
        destination[2] = bottomLeft;
        destination[3] = topRight;
        destination[4] = bottomRight;
        destination[5] = bottomLeft;
    }

    private Result GrowBuffers(int vertexCount)
    {
        if (_transferBuffer != null && vertexCount <= _vertexCapacity)
        {
            return Result.Success;
        }

        _transferBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _transferBuffer = null;
        _vertexBuffer = null;

        _vertexCapacity = Math.Max(vertexCount + (vertexCount / 2), 6 * 256);
        var vertexBufferResult = _device.CreateDataBuffer<UIVertex>(_vertexCapacity, "UI vertices");
        if (!vertexBufferResult.TryGetValue(out _vertexBuffer))
        {
            return vertexBufferResult.Error;
        }

        var transferBufferResult = _device.CreateUploadTransferBuffer(_vertexCapacity * Unsafe.SizeOf<UIVertex>());
        return transferBufferResult.TryGetValue(out _transferBuffer) ? Result.Success : transferBufferResult.Error;
    }

    private Result CreateResources(GpuTextureFormat colorFormat, GpuTextureFormat depthFormat)
    {
        var depthTestedPipelineResult = CreatePipeline(colorFormat, depthFormat, true);
        if (!depthTestedPipelineResult.TryGetValue(out _depthTestedPipeline))
        {
            return depthTestedPipelineResult.Error;
        }

        var overlayPipelineResult = CreatePipeline(colorFormat, depthFormat, false);
        if (!overlayPipelineResult.TryGetValue(out _overlayPipeline))
        {
            return overlayPipelineResult.Error;
        }

        var depthTestedTextRendererResult = TextRenderer.Create(_device, colorFormat, depthFormat);
        if (!depthTestedTextRendererResult.TryGetValue(out _depthTestedTextRenderer))
        {
            return depthTestedTextRendererResult.Error;
        }

        var overlayTextRendererResult = TextRenderer.Create(_device, colorFormat, depthFormat, false);
        if (!overlayTextRendererResult.TryGetValue(out _overlayTextRenderer))
        {
            return overlayTextRendererResult.Error;
        }

        var samplerResult = CreateSampler();
        if (!samplerResult.TryGetValue(out _sampler))
        {
            return samplerResult.Error;
        }

        var whiteTextureResult = CreateWhiteTexture();
        return whiteTextureResult.TryGetValue(out _whiteTexture) ? Result.Success : whiteTextureResult.Error;
    }

    private void DisposeDrawing()
    {
        _transferBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _whiteTexture?.Dispose();
        _sampler?.Dispose();
        _overlayTextRenderer?.Dispose();
        _depthTestedTextRenderer?.Dispose();
        _overlayPipeline?.Dispose();
        _depthTestedPipeline?.Dispose();
    }

    private Result<GpuGraphicsPipeline> CreatePipeline(
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat,
        bool isDepthTested)
    {
        var vertexShaderResult = LoadShader(GpuGraphicsShaderStage.Vertex);
        if (!vertexShaderResult.TryGetValue(out var vertexShader))
        {
            return vertexShaderResult.Error;
        }

        using (vertexShader)
        {
            var fragmentShaderResult = LoadShader(GpuGraphicsShaderStage.Fragment);
            if (!fragmentShaderResult.TryGetValue(out var fragmentShader))
            {
                return fragmentShaderResult.Error;
            }

            using (fragmentShader)
            {
                return CreatePipeline(vertexShader, fragmentShader, colorFormat, depthFormat, isDepthTested);
            }
        }
    }

    private Result<GpuGraphicsPipeline> CreatePipeline(
        GpuGraphicsShader vertexShader,
        GpuGraphicsShader fragmentShader,
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat,
        bool isDepthTested)
    {
        using var options = new GpuGraphicsPipelineOptions
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        options.SetRenderTargetColor(colorFormat);
        options.SetVertexAttributes<UIVertex>();
        options.SetVertexBufferDescription<UIVertex>();
        options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
        if (depthFormat != GpuTextureFormat.Invalid)
        {
            options.IsEnabledDepthStencilRenderTarget = true;
            options.DepthStencilRenderTargetFormat = depthFormat;
            options.DepthStencilState.IsEnabledDepthTest = isDepthTested;
            options.DepthStencilState.CompareOp = GpuCompareOp.LessOrEqual;
        }

        var blendState = options.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.One;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        return _device.CreateGraphicsPipeline(options);
    }

    private Result<GpuGraphicsShader> LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(GameUI).Assembly.GetManifestResourceStream("UI.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.CreateGraphicsShader("UI", cookedShader, stage);
    }

    private Result<GpuSampler> CreateSampler()
    {
        using var options = new GpuSamplerOptions
        {
            MagnificationFilterMode = GpuSamplerFilterMode.Linear,
            MinificationFilterMode = GpuSamplerFilterMode.Linear,
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return _device.CreateSampler(options);
    }

    private Result<GpuTexture> CreateWhiteTexture()
    {
        using var options = new GpuTextureOptions
        {
            Name = "UI white",
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler,
            Width = 1,
            Height = 1,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        var transferBufferResult = _device.CreateUploadTransferBuffer(4);
        if (!transferBufferResult.TryGetValue(out var transferBuffer))
        {
            return transferBufferResult.Error;
        }

        using (transferBuffer)
        {
            var commandBufferResult = _device.GetCommandBuffer();
            if (!commandBufferResult.TryGetValue(out var commandBuffer))
            {
                return commandBufferResult.Error;
            }

            var textureResult = _device.CreateTexture(options);
            if (!textureResult.TryGetValue(out var texture))
            {
                commandBuffer.Cancel();
                return textureResult.Error;
            }

            transferBuffer.MapAsSpan().Fill(byte.MaxValue);
            transferBuffer.Unmap();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, texture, 1, 1);
                copyPass.End();
            }

            commandBuffer.Submit();
            return texture;
        }
    }

    private readonly record struct UIBatch(
        GpuTexture Texture,
        int FirstVertex,
        int VertexCount);

    private readonly record struct UIBoxCorners(
        Vector2 Center,
        Vector2 HalfSize,
        Vector2 Direction,
        Vector4 Shape,
        Vector4 Fill,
        Vector4 Border,
        float InnerGlow,
        Vector4 InnerGlowColor)
    {
        public UIVertex Create(Vector2 fromCenter)
        {
            var turned = new Vector2(
                (fromCenter.X * Direction.X) - (fromCenter.Y * Direction.Y),
                (fromCenter.X * Direction.Y) + (fromCenter.Y * Direction.X));
            var size = Vector2.Max(HalfSize * 2, new Vector2(0.0001f));
            var texCoord = (fromCenter / size) + new Vector2(0.5f);
            return new UIVertex(Center + turned, fromCenter, HalfSize, Shape, Fill, Border, texCoord, InnerGlow, InnerGlowColor);
        }
    }
}
