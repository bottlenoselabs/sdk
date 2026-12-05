// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Parameters for creating a <see cref="GpuGraphicsPipeline" />.
/// </summary>
[PublicAPI]
public class GpuGraphicsPipelineOptions : BaseOptions
{
    /// <summary>
    ///     Gets or sets the <see cref="GpuGraphicsShader" /> instance used in the per-vertex stage of the graphics
    ///     pipeline.
    /// </summary>
    public GpuGraphicsShader? VertexShader { get; set; }

    /// <summary>
    ///     Gets or sets the <see cref="GpuGraphicsShader" /> instance used in the per-fragment (per-pixel) stage of the
    ///     graphics pipeline.
    /// </summary>
    public GpuGraphicsShader? FragmentShader { get; set; }

    /// <summary>
    ///     The <see cref="GpuGraphicsPipelineVertexInputState" /> used in per-vertex stage of the graphics pipeline.
    /// </summary>
    public GpuGraphicsPipelineVertexInputState VertexInputState;

    /// <summary>
    ///     Gets or sets <see cref="GpuGraphicsPipelineVertexPrimitiveType" /> used in multiple stages of the graphics
    ///     pipeline.
    /// </summary>
    public GpuGraphicsPipelineVertexPrimitiveType PrimitiveType { get; set; }

    /// <summary>
    ///     Gets or sets the configuration for the rasterization stage of the graphics pipeline.
    /// </summary>
    public GpuGraphicsPipelineRasterizerState RasterizerState { get; set; } = new();

    /// <summary>
    ///     Gets or sets the number of samples per pixel, for smooth edges: 1, 2, 4 or 8. It has to be the same as
    ///     <see cref="GpuTextureOptions.SamplesCount" /> of the textures that the pipeline draws into.
    ///     <see cref="GpuDevice.IsSamplesCountSupported" /> tells which ones the GPU can do.
    /// </summary>
    public int SamplesCount { get; set; } = 1;

    /// <summary>
    ///     Gets or sets the depth-stencil state of the graphics pipeline.
    /// </summary>
    public GpuGraphicsPipelineDepthStencilState DepthStencilState { get; set; } = new();

    /// <summary>
    ///     Gets or sets the texel format of the depth-stencil render-target. Ignored if
    ///     <see cref="IsEnabledDepthStencilRenderTarget" /> is <c>false</c>.
    /// </summary>
    public GpuTextureFormat DepthStencilRenderTargetFormat { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether the graphics pipeline has a depth-stencil render-target.
    /// </summary>
    public bool IsEnabledDepthStencilRenderTarget { get; set; }

    /// <summary>
    ///     Gets the span of color render-target descriptions.
    /// </summary>
    public ImmutableArray<GpuGraphicsPipelineColorRenderTargetDescription> ColorRenderTargets { get; private set; } = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="GpuGraphicsPipelineOptions" /> class.
    /// </summary>
    /// <param name="allocator">
    ///     The allocator to use for temporary interoperability allocations. If <c>null</c>, a
    ///     <see cref="ArenaNativeAllocator" /> is used with a capacity of 1 KB.
    /// </param>
    public GpuGraphicsPipelineOptions(
        INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    /// <summary>
    ///     Sets the graphics pipeline to use a single render-target as color format of the swapchain.
    /// </summary>
    /// <param name="swapchain">The swapchain.</param>
    public void SetRenderTargetColor(GpuSwapchain swapchain)
    {
        SetRenderTargetColor(swapchain.TextureFormat);
    }

    /// <summary>
    ///     Sets one color render target, of <paramref name="format" />, for drawing into a texture of that format instead of a
    ///     window's swapchain.
    /// </summary>
    /// <param name="format">The format of the texture the pipeline draws into.</param>
    public void SetRenderTargetColor(GpuTextureFormat format)
    {
        var colorRenderTarget = new GpuGraphicsPipelineColorRenderTargetDescription
        {
            Format = format
        };
        ColorRenderTargets = [colorRenderTarget];
    }

    /// <summary>
    ///     Sets <see cref="VertexInputState" /> with the vertex data attributes that controls how vertices are fetched
    ///     from one or more vertex buffers and mapped into the per-vertex stage of the graphics pipeline: one per vertex element
    ///     of <typeparamref name="TVertex" />.
    /// </summary>
    /// <typeparam name="TVertex">
    ///     The type of vertex: a <c>partial</c> struct with <see cref="GpuVertexAttribute" />, which implements
    ///     <see cref="IGpuVertex" /> at compile time.
    /// </typeparam>
    /// <exception cref="ArgumentException"><typeparamref name="TVertex" /> has no vertex elements.</exception>
    public unsafe void SetVertexAttributes<TVertex>()
        where TVertex : unmanaged, IGpuVertex
    {
        var vertexElements = TVertex.VertexElements;
        if (vertexElements.IsEmpty)
        {
            throw new ArgumentException($"Vertex type {typeof(TVertex).Name} has no vertex elements.");
        }

        ref var vertexInputState = ref VertexInputState;
        vertexInputState.VertexAttributeCount = vertexElements.Length;
        var vertexAttributes = Allocator.AllocateArray<SDL_GPUVertexAttribute>(vertexElements.Length);
        vertexInputState.VertexAttributesArrayPointer = (IntPtr)vertexAttributes;

        for (var i = 0; i < vertexElements.Length; i++)
        {
            var vertexElement = vertexElements[i];
            ref var vertexAttribute = ref vertexAttributes[i];
            vertexAttribute.location = (uint)vertexElement.Location;
            vertexAttribute.buffer_slot = 0;
            vertexAttribute.format = (SDL_GPUVertexElementFormat)vertexElement.Format;
            vertexAttribute.offset = (uint)vertexElement.Offset;
        }
    }

    /// <summary>
    ///     Sets <see cref="VertexInputState" /> with layout information of a single vertex buffer that controls how
    ///     vertices are fetched and mapped into the per-vertex stage of the graphics pipeline.
    /// </summary>
    /// <typeparam name="TVertex">The type of vertex.</typeparam>
    public unsafe void SetVertexBufferDescription<TVertex>()
        where TVertex : unmanaged
    {
        ref var vertexInputState = ref VertexInputState;
        vertexInputState.VertexBufferDescriptionCount = 1;
        var vertexBufferDescriptions = Allocator
            .AllocateArray<SDL_GPUVertexBufferDescription>(1);
        vertexInputState.VertexBufferDescriptionsArrayPointer = (IntPtr)vertexBufferDescriptions;

        ref var vertexBufferDescription = ref vertexBufferDescriptions[0];
        vertexBufferDescription.slot = 0;
        vertexBufferDescription.input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX;
        vertexBufferDescription.instance_step_rate = 0;
        vertexBufferDescription.pitch = (uint)sizeof(TVertex);
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        VertexShader = null;
        FragmentShader = null;
        VertexInputState = default;
        PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList;
        RasterizerState.Reset();
        SamplesCount = 1;
        DepthStencilState.Reset();
        IsEnabledDepthStencilRenderTarget = false;
        DepthStencilRenderTargetFormat = GpuTextureFormat.Invalid;

        foreach (var colorRenderTarget in ColorRenderTargets)
        {
            colorRenderTarget.Reset();
        }

        ColorRenderTargets = [];
    }
}
