// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuGraphicsPipelineOptions : BaseOptions
{
    public GpuGraphicsShader? VertexShader { get; set; }

    public GpuGraphicsShader? FragmentShader { get; set; }

    public GpuGraphicsPipelineVertexInputState VertexInputState;

    public GpuGraphicsPipelineVertexPrimitiveType PrimitiveType { get; set; }

    public GpuGraphicsPipelineRasterizerState RasterizerState { get; set; } = new();

    public int SamplesCount { get; set; } = 1;

    public GpuGraphicsPipelineDepthStencilState DepthStencilState { get; set; } = new();

    public GpuTextureFormat DepthStencilRenderTargetFormat { get; set; }

    public bool IsEnabledDepthStencilRenderTarget { get; set; }

    public ImmutableArray<GpuGraphicsPipelineColorRenderTargetDescription> ColorRenderTargets { get; private set; } = [];

    public GpuGraphicsPipelineOptions(
        INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    public void SetRenderTargetColor(GpuSwapchain swapchain)
    {
        SetRenderTargetColor(swapchain.TextureFormat);
    }

    public void SetRenderTargetColor(GpuTextureFormat format)
    {
        var colorRenderTarget = new GpuGraphicsPipelineColorRenderTargetDescription
        {
            Format = format
        };
        ColorRenderTargets = [colorRenderTarget];
    }

    public unsafe void SetVertexAttributes<TVertex>()
        where TVertex : unmanaged, IGpuVertex
    {
        var vertexElements = TVertex.VertexElements;
        if (Checks.IsEnabled && vertexElements.IsEmpty)
        {
            Checks.Fail($"GpuGraphicsPipelineOptions.SetVertexAttributes takes a vertex type with vertex elements, and {typeof(TVertex).Name} has none.");
            return;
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
