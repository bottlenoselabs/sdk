// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Text;

[PublicAPI]
public sealed class TextRenderer : Disposable
{
    private const float EffectMargin = 1;

    private readonly GpuDevice _device;
    private readonly bool _isLinearTarget;
    private readonly List<Item> _items = [];
    private GpuGraphicsPipeline? _pipeline;
    private GpuSampler? _sampler;
    private GpuDataBuffer? _vertexBuffer;
    private GpuTransferBuffer? _transferBuffer;
    private int _vertexCapacity;
    private bool _isUploaded;

    private TextRenderer(GpuDevice device, GpuTextureFormat colorFormat)
    {
        _device = device;
        _isLinearTarget = IsSrgb(colorFormat);
    }

    public static Matrix4x4 CreateScreenProjection(float width, float height)
    {
        return Matrix4x4.CreateOrthographicOffCenter(0, width, height, 0, 0, 1);
    }

    public static bool TryCreate(
        GpuDevice device,
        GpuTextureFormat colorFormat,
        [NotNullWhen(true)] out TextRenderer? renderer,
        GpuTextureFormat depthFormat = GpuTextureFormat.Invalid,
        bool isDepthTested = true)
    {
        renderer = new TextRenderer(device, colorFormat);
        if (renderer.TryCreatePipeline(colorFormat, depthFormat, isDepthTested) && renderer.TryCreateSampler())
        {
            return true;
        }

        renderer.Dispose();
        renderer = null;
        return false;
    }

    public void Add(
        GpuText text,
        Matrix4x4 transform,
        Rgba32F color)
    {
        Add(text, transform, new TextStyle(color));
    }

    public void Add(
        GpuText text,
        Matrix4x4 transform,
        in TextStyle style)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("TextRenderer.Add is for a text renderer that isn't disposed, and this one was disposed.");
            return;
        }

        if (_isUploaded)
        {
            _items.Clear();
            _isUploaded = false;
        }

        _items.Add(new Item(text, transform, style));
    }

    public bool TryUpload(GpuCommandBuffer commandBuffer)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("TextRenderer.TryUpload is for a text renderer that isn't disposed, and this one was disposed.");
            return false;
        }

        _isUploaded = true;
        var vertexCount = 0;
        for (var i = 0; i < _items.Count; i++)
        {
            var vertices = _items[i].Text.Vertices;
            _items[i] = _items[i] with { FirstVertex = vertexCount, VertexCount = vertices.Length };
            vertexCount += vertices.Length;
        }

        if (vertexCount == 0)
        {
            return true;
        }

        if (!TryGrowBuffers(vertexCount))
        {
            return false;
        }

        var destination = MemoryMarshal.Cast<byte, TextVertex>(_transferBuffer!.MapAsSpan(true));
        foreach (var item in _items)
        {
            item.Text.Vertices.CopyTo(destination[item.FirstVertex..]);
        }

        _transferBuffer.Unmap();
        using var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(_transferBuffer, 0, _vertexBuffer, 0, vertexCount * Unsafe.SizeOf<TextVertex>(), true);
        copyPass.End();
        return true;
    }

    public void Draw(GpuRenderPass renderPass, Matrix4x4 viewProjection)
    {
        Draw(renderPass, viewProjection, 0, _items.Count);
    }

    public void Draw(
        GpuRenderPass renderPass,
        Matrix4x4 viewProjection,
        int firstText,
        int textCount)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("TextRenderer.Draw is for a text renderer that isn't disposed, and this one was disposed.");
            return;
        }

        if (Checks.IsEnabled && (firstText < 0 || textCount < 0 || firstText + textCount > _items.Count))
        {
            Checks.Fail($"TextRenderer.Draw draws texts from 0 to {_items.Count}, not {textCount} from {firstText}.");
            return;
        }

        if (!_isUploaded || _pipeline == null || _vertexBuffer == null || textCount == 0)
        {
            return;
        }

        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        for (var i = firstText; i < firstText + textCount; i++)
        {
            var item = _items[i];
            if (item.VertexCount > 0)
            {
                DrawItem(renderPass, item, viewProjection);
            }
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        _transferBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _sampler?.Dispose();
        _pipeline?.Dispose();
    }

    private void DrawItem(
        GpuRenderPass renderPass,
        Item item,
        Matrix4x4 viewProjection)
    {
        var resources = item.Text.Font.Resources;
        var style = item.Style;
        var commandBuffer = renderPass.CommandBuffer;

        var atlasPixelsPerEm = resources.Size;
        var maximumEffect = (resources.DistanceRange / 2) - EffectMargin;
        var outlineWidth = Math.Clamp(style.OutlineWidth * atlasPixelsPerEm, 0, maximumEffect);
        var softness = Math.Clamp(style.ShadowSoftness * atlasPixelsPerEm, 0, 2 * (maximumEffect - outlineWidth));
        var atlasSize = new Vector2(resources.Atlas.Width, resources.Atlas.Height);
        var emsToUnits = Matrix4x4.CreateScale(item.Text.Size, item.Text.Size, 1);
        renderPass.BindFragmentSampler(resources.Atlas, _sampler!);

        if (style.ShadowColor.A > 0)
        {
            var shadowOffset = Matrix4x4.CreateTranslation(style.ShadowOffset.X, style.ShadowOffset.Y, 0);
            commandBuffer.PushVertexShaderUniformData(new TextVertexUniforms(shadowOffset * emsToUnits * item.Transform * viewProjection));
            commandBuffer.PushFragmentShaderUniformData(new TextFragmentUniforms(
                ToShaderColor(style.ShadowColor),
                Vector4.Zero,
                atlasSize,
                resources.DistanceRange,
                outlineWidth,
                softness,
                1));
            renderPass.DrawPrimitives(item.VertexCount, 1, item.FirstVertex, 0);
        }

        commandBuffer.PushVertexShaderUniformData(new TextVertexUniforms(emsToUnits * item.Transform * viewProjection));
        commandBuffer.PushFragmentShaderUniformData(new TextFragmentUniforms(
            ToShaderColor(style.Color),
            ToShaderColor(style.OutlineColor),
            atlasSize,
            resources.DistanceRange,
            outlineWidth,
            0,
            0));
        renderPass.DrawPrimitives(item.VertexCount, 1, item.FirstVertex, 0);
    }

    private Vector4 ToShaderColor(Rgba32F color)
    {
        var vector = new Vector4(color.R, color.G, color.B, color.A);
        if (!_isLinearTarget)
        {
            return vector;
        }

        return new Vector4(ToLinear(color.R), ToLinear(color.G), ToLinear(color.B), color.A);
    }

    private static float ToLinear(float srgb)
    {
        return srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);
    }

    private static bool IsSrgb(GpuTextureFormat format)
    {
        return format is
            (>= GpuTextureFormat.R8G8B8A8_UNORM_SRGB and <= GpuTextureFormat.BC7_RGBA_UNORM_SRGB) or
            (>= GpuTextureFormat.ASTC_4x4_UNORM_SRGB and <= GpuTextureFormat.ASTC_12x12_UNORM_SRGB);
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

        _vertexCapacity = Math.Max(vertexCount + (vertexCount / 2), 6 * 256);
        return _device.TryCreateDataBuffer<TextVertex>(_vertexCapacity, out _vertexBuffer, "Text vertices") &&
               _device.TryCreateUploadTransferBuffer(_vertexCapacity * Unsafe.SizeOf<TextVertex>(), out _transferBuffer);
    }

    private bool TryCreatePipeline(
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat,
        bool isDepthTested)
    {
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
        options.SetVertexAttributes<TextVertex>();
        options.SetVertexBufferDescription<TextVertex>();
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
        return _device.TryCreateGraphicsPipeline(options, out _pipeline);
    }

    private GpuGraphicsShader? LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(TextRenderer).Assembly.GetManifestResourceStream("Text.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.TryCreateGraphicsShader("Text", cookedShader, stage, out var shader) ? shader : null;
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

    private readonly record struct Item(
        GpuText Text,
        Matrix4x4 Transform,
        TextStyle Style,
        int FirstVertex = 0,
        int VertexCount = 0);
}
