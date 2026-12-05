// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine.Text;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

// Each box is two triangles, and each panel draws its boxes, a batch for each image in a row, then its texts over them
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

    /// <summary>
    ///     Ends the frame, and attempts to copy its panels to the GPU, before the render pass.
    /// </summary>
    /// <param name="commandBuffer">The command buffer of the frame.</param>
    /// <returns><c>true</c> if the panels can be drawn; otherwise, <c>false</c>.</returns>
    public bool TryUpload(GpuCommandBuffer commandBuffer)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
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
            if (!TryGrowBuffers(vertexCount))
            {
                return false;
            }

            // Cycled: the GPU can still be drawing the previous frame with what the buffers had
            var destination = MemoryMarshal.Cast<byte, UIVertex>(_transferBuffer!.MapAsSpan(true));
            _vertices.AsSpan(0, vertexCount).CopyTo(destination);
            _transferBuffer.Unmap();
            using var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToDataBuffer(_transferBuffer, 0, _vertexBuffer, 0, vertexCount * Unsafe.SizeOf<UIVertex>(), true);
            copyPass.End();
        }

        return _depthTestedTextRenderer!.TryUpload(commandBuffer) && _overlayTextRenderer!.TryUpload(commandBuffer);
    }

    /// <summary>
    ///     Draws the panels: those in the world that are hidden behind what's closer first, then the others in the order they were begun.
    ///     Draw them after the world.
    /// </summary>
    /// <param name="renderPass">
    ///     The render pass, of the window's texture, and of a depth texture in the format the user interface was created with, if it was.
    /// </param>
    public void Draw(GpuRenderPass renderPass)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_isUploaded)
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

    // The panels that are depth tested first, so what's over them isn't hidden by them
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

    // The rectangle is bigger than the box by its glow, and a unit more for its smooth edge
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

    private bool TryGrowBuffers(int vertexCount)
    {
        if (_transferBuffer != null && vertexCount <= _vertexCapacity)
        {
            return true;
        }

        _transferBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _transferBuffer = null;
        _vertexBuffer = null;

        // More than needed now, so that a bigger user interface doesn't make new buffers every time
        _vertexCapacity = Math.Max(vertexCount + (vertexCount / 2), 6 * 256);
        return _device.TryCreateDataBuffer<UIVertex>(_vertexCapacity, out _vertexBuffer, "UI vertices") &&
               _device.TryCreateUploadTransferBuffer(_vertexCapacity * Unsafe.SizeOf<UIVertex>(), out _transferBuffer);
    }

    private bool TryCreateResources(GpuTextureFormat colorFormat, GpuTextureFormat depthFormat)
    {
        return TryCreatePipeline(colorFormat, depthFormat, true, out _depthTestedPipeline) &&
               TryCreatePipeline(colorFormat, depthFormat, false, out _overlayPipeline) &&
               TextRenderer.TryCreate(_device, colorFormat, out _depthTestedTextRenderer, depthFormat) &&
               TextRenderer.TryCreate(_device, colorFormat, out _overlayTextRenderer, depthFormat, false) &&
               TryCreateSampler() &&
               TryCreateWhiteTexture();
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

    private bool TryCreatePipeline(
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat,
        bool isDepthTested,
        out GpuGraphicsPipeline? pipeline)
    {
        pipeline = null;
        using var vertexShader = LoadShader(GpuGraphicsShaderStage.Vertex);
        using var fragmentShader = LoadShader(GpuGraphicsShaderStage.Fragment);
        if (vertexShader == null || fragmentShader == null)
        {
            return false;
        }

        using var options = new GpuGraphicsPipelineOptions
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        options.SetRenderTargetColor(colorFormat);
        options.SetVertexAttributes<UIVertex>();
        options.SetVertexBufferDescription<UIVertex>();
        // Panels can be seen from behind, in 3D
        options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
        if (depthFormat != GpuTextureFormat.Invalid)
        {
            options.IsEnabledDepthStencilRenderTarget = true;
            options.DepthStencilRenderTargetFormat = depthFormat;
            options.DepthStencilState.IsEnabledDepthTest = isDepthTested;
            options.DepthStencilState.CompareOp = GpuCompareOp.LessOrEqual;
        }

        // The shader's colors are premultiplied by their alpha, so a border's edge blends into the fill without a dark seam
        var blendState = options.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.One;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        return _device.TryCreateGraphicsPipeline(options, out pipeline);
    }

    private GpuGraphicsShader? LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(GameUI).Assembly.GetManifestResourceStream("UI.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.TryCreateGraphicsShader("UI", cookedShader, stage, out var shader) ? shader : null;
    }

    private bool TryCreateSampler()
    {
        using var options = new GpuSamplerOptions
        {
            MagnificationFilterMode = GpuSamplerFilterMode.Linear,
            MinificationFilterMode = GpuSamplerFilterMode.Linear,
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return _device.TryCreateSampler(options, out _sampler);
    }

    // Boxes without an image sample this, so they're drawn with the same shader
    private bool TryCreateWhiteTexture()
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
        if (!_device.TryCreateUploadTransferBuffer(4, out var transferBuffer))
        {
            return false;
        }

        // SDL keeps the buffer until the GPU has copied it
        using (transferBuffer)
        {
            if (!_device.TryCreateTexture(options, out _whiteTexture))
            {
                return false;
            }

            transferBuffer.MapAsSpan().Fill(byte.MaxValue);
            transferBuffer.Unmap();
            var commandBuffer = _device.GetCommandBuffer();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, _whiteTexture, 1, 1);
                copyPass.End();
            }

            commandBuffer.Submit();
            return true;
        }
    }

    // The boxes of a panel in a row with the same image
    private readonly record struct UIBatch(
        GpuTexture Texture,
        int FirstVertex,
        int VertexCount);

    // Makes the vertices at a box's rectangle's corners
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
            // Turned by the box's direction, for lines
            var turned = new Vector2(
                (fromCenter.X * Direction.X) - (fromCenter.Y * Direction.Y),
                (fromCenter.X * Direction.Y) + (fromCenter.Y * Direction.X));
            var size = Vector2.Max(HalfSize * 2, new Vector2(0.0001f));
            var texCoord = (fromCenter / size) + new Vector2(0.5f);
            return new UIVertex(Center + turned, fromCenter, HalfSize, Shape, Fill, Border, texCoord, InnerGlow, InnerGlowColor);
        }
    }
}
