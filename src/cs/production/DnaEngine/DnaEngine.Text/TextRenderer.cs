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

/// <summary>
///     Draws texts with the GPU, sharp at any size and angle: on the screen, or in a 3D world. It has its own shader.
/// </summary>
/// <remarks>
///     Each frame, <see cref="Add(GpuText, Matrix4x4, in TextStyle)" /> the texts to draw, then <see cref="TryUpload" /> them before the
///     render pass, and <see cref="Draw(GpuRenderPass, Matrix4x4)" /> them in it.
/// </remarks>
/// <example>
///     <code>
///     // Once
///     device.TryLoadFont("Fonts/Title.font", out var font);
///     TextRenderer.TryCreate(device, window.Swapchain!.TextureFormat, out var textRenderer);
///     var score = font.CreateText("Score: 0");
///     score.Size = 32;
///
///     // Each frame
///     score.SetString($"Score: {points}");
///     textRenderer.Add(score, Matrix4x4.CreateTranslation(20, 20, 0), Rgba32F.White);
///     textRenderer.TryUpload(commandBuffer);
///     // In the render pass
///     textRenderer.Draw(renderPass, TextRenderer.CreateScreenProjection(width, height));
///     </code>
/// </example>
[PublicAPI]
public sealed class TextRenderer : Disposable
{
    // The distances in the atlas reach half of its distance range out of the glyphs. Effects stop a pixel before that, where they
    // would be cut off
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

    /// <summary>
    ///     Makes a projection for texts on the screen, or in a texture: units are pixels, from the top left corner.
    /// </summary>
    /// <param name="width">The width of the window or texture, in pixels.</param>
    /// <param name="height">The height of the window or texture, in pixels.</param>
    /// <returns>The projection, for <see cref="Draw(GpuRenderPass, Matrix4x4)" />.</returns>
    public static Matrix4x4 CreateScreenProjection(float width, float height)
    {
        return Matrix4x4.CreateOrthographicOffCenter(0, width, height, 0, 0, 1);
    }

    /// <summary>
    ///     Attempts to create a text renderer.
    /// </summary>
    /// <param name="device">The device to draw with.</param>
    /// <param name="colorFormat">The format of the texture to draw in, such as a window's <see cref="GpuSwapchain.TextureFormat" />.</param>
    /// <param name="renderer">If successful, the renderer; otherwise, <c>null</c>.</param>
    /// <param name="depthFormat">
    ///     The format of the render pass's depth texture, if it has one. Texts are then hidden behind what's closer, as in a 3D world, but
    ///     don't hide what's drawn after them: draw them after everything else.
    /// </param>
    /// <param name="isDepthTested">
    ///     Whether texts are hidden behind what's closer, with a <paramref name="depthFormat" />. Without, texts are over everything, such as
    ///     those on the screen in the same render pass as a 3D world.
    /// </param>
    /// <returns><c>true</c> if the renderer was created; otherwise, <c>false</c>.</returns>
    public static bool TryCreate(
        GpuDevice device,
        GpuTextureFormat colorFormat,
        [NotNullWhen(true)] out TextRenderer? renderer,
        GpuTextureFormat depthFormat = GpuTextureFormat.Invalid,
        bool isDepthTested = true)
    {
        ArgumentNullException.ThrowIfNull(device);

        renderer = new TextRenderer(device, colorFormat);
        if (renderer.TryCreatePipeline(colorFormat, depthFormat, isDepthTested) && renderer.TryCreateSampler())
        {
            return true;
        }

        renderer.Dispose();
        renderer = null;
        return false;
    }

    /// <summary>
    ///     Adds a text to draw in one color.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="transform">Where to draw it: for example, a translation to where its top left corner is.</param>
    /// <param name="color">Its color.</param>
    public void Add(
        GpuText text,
        Matrix4x4 transform,
        Rgba32F color)
    {
        Add(text, transform, new TextStyle(color));
    }

    /// <summary>
    ///     Adds a text to draw.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="transform">
    ///     Where to draw it: for example, a translation to where its top left corner is. Its y goes down, so in a 3D world where y is up,
    ///     start with <c>Matrix4x4.CreateScale(1, -1, 1)</c>.
    /// </param>
    /// <param name="style">How to draw it.</param>
    public void Add(
        GpuText text,
        Matrix4x4 transform,
        in TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        if (_isUploaded)
        {
            // A new frame
            _items.Clear();
            _isUploaded = false;
        }

        _items.Add(new Item(text, transform, style));
    }

    /// <summary>
    ///     Attempts to copy the texts that were added to the GPU, before the render pass.
    /// </summary>
    /// <param name="commandBuffer">The command buffer of the frame.</param>
    /// <returns><c>true</c> if the texts can be drawn; otherwise, <c>false</c>.</returns>
    public bool TryUpload(GpuCommandBuffer commandBuffer)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);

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

        // Cycled: the GPU can still be drawing the previous frame with what the buffers had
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

    /// <summary>
    ///     Draws the texts, in the order they were added. Then the next <see cref="Add(GpuText, Matrix4x4, in TextStyle)" /> starts a new
    ///     frame.
    /// </summary>
    /// <param name="renderPass">The render pass, of a texture in the color format that the renderer was created with.</param>
    /// <param name="viewProjection">
    ///     The camera's view and projection, multiplied, or <see cref="CreateScreenProjection" /> for texts on the screen.
    /// </param>
    public void Draw(GpuRenderPass renderPass, Matrix4x4 viewProjection)
    {
        Draw(renderPass, viewProjection, 0, _items.Count);
    }

    /// <summary>
    ///     Draws some of the texts, in the order they were added, such as those of one panel of a user interface, before what's drawn over
    ///     them.
    /// </summary>
    /// <param name="renderPass">The render pass, of a texture in the color format that the renderer was created with.</param>
    /// <param name="viewProjection">
    ///     The camera's view and projection, multiplied, or <see cref="CreateScreenProjection" /> for texts on the screen.
    /// </param>
    /// <param name="firstText">The first text to draw: 0 for the first that was added in this frame.</param>
    /// <param name="textCount">How many texts to draw.</param>
    public void Draw(
        GpuRenderPass renderPass,
        Matrix4x4 viewProjection,
        int firstText,
        int textCount)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(firstText);
        ArgumentOutOfRangeException.ThrowIfNegative(textCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstText + textCount, _items.Count, nameof(textCount));

        if (!_isUploaded || _vertexBuffer == null || textCount == 0)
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

    /// <inheritdoc />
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

        // Ems are the text's size in units, and the atlas has the distances in its pixels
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

    // Colors are sRGB. A texture in an sRGB format turns linear ones into sRGB when it's drawn in, so it needs them linear
    private Vector4 ToShaderColor(Rgba32F color)
    {
        var vector = new Vector4(color.R, color.G, color.B, color.A);
        if (!_isLinearTarget)
        {
            return vector;
        }

        return new Vector4(ToLinear(color.R), ToLinear(color.G), ToLinear(color.B), color.A);
    }

    // sRGB is a curve, with a straight line for the darkest colors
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

        // More than needed now, so that a longer text doesn't make new buffers every time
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
        // Texts can be seen from behind, in 3D
        options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
        if (depthFormat != GpuTextureFormat.Invalid)
        {
            options.IsEnabledDepthStencilRenderTarget = true;
            options.DepthStencilRenderTargetFormat = depthFormat;
            options.DepthStencilState.IsEnabledDepthTest = isDepthTested;
            options.DepthStencilState.CompareOp = GpuCompareOp.LessOrEqual;
        }

        // The shader's colors are premultiplied by their alpha, so the outline's edge blends into the glyphs' without a dark seam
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
        // Linear: the distances between the atlas's pixels are what keeps the edges sharp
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
