// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     Vertex types with <see cref="GpuVertexAttribute" />, compiled with the generator, as a game's are.
/// </summary>
public sealed partial class GpuVertexTests
{
    [Fact]
    public void ElementsAreTheFieldsInOrderWithFormatsAndOffsets()
    {
        Assert.Equal(
            [
                new GpuVertexElement(0, GpuVertexElementFormat.Float3, 0),
                new GpuVertexElement(1, GpuVertexElementFormat.Float3, 12),
                new GpuVertexElement(2, GpuVertexElementFormat.UByte4Norm, 24)
            ],
            VertexElements<PositionNormalColorVertex>());
    }

    [Fact]
    public void ElementsFollowTheStructsPadding()
    {
        // The color is 4 bytes with an alignment of 1, then the position is aligned to 4; the struct is 4-aligned overall
        Assert.Equal(
            [
                new GpuVertexElement(0, GpuVertexElementFormat.UByte4Norm, 0),
                new GpuVertexElement(1, GpuVertexElementFormat.Float2, 4),
                new GpuVertexElement(2, GpuVertexElementFormat.Int, 12),
                new GpuVertexElement(3, GpuVertexElementFormat.UInt, 16),
                new GpuVertexElement(4, GpuVertexElementFormat.Float, 20),
                new GpuVertexElement(5, GpuVertexElementFormat.Float4, 24),
                new GpuVertexElement(6, GpuVertexElementFormat.Float4, 40)
            ],
            VertexElements<AllFormatsVertex>());
    }

    [Fact]
    public void ElementsFollowExplicitOffsets()
    {
        Assert.Equal(
            [
                new GpuVertexElement(0, GpuVertexElementFormat.Float3, 16),
                new GpuVertexElement(1, GpuVertexElementFormat.UByte4Norm, 0)
            ],
            VertexElements<ExplicitLayoutVertex>());
    }

    [Fact]
    public void ElementsIncludeReadOnlyAndPrivateFieldsOfNestedTypes()
    {
        Assert.Equal(
            [
                new GpuVertexElement(0, GpuVertexElementFormat.Float2, 0),
                new GpuVertexElement(1, GpuVertexElementFormat.Float, 8)
            ],
            VertexElements<Container.Vertex>());
    }

    [Fact]
    public unsafe void SetVertexAttributesWritesOneAttributePerElement()
    {
        using var options = new GpuGraphicsPipelineOptions();
        options.SetVertexAttributes<PositionNormalColorVertex>();

        Assert.Equal(3, options.VertexInputState.VertexAttributeCount);
        var attributes = new ReadOnlySpan<SDL_GPUVertexAttribute>(
            (void*)options.VertexInputState.VertexAttributesArrayPointer,
            options.VertexInputState.VertexAttributeCount);
        Assert.Equal(
            [
                (0u, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 0u),
                (1u, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 12u),
                (2u, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM, 24u)
            ],
            attributes.ToArray().Select(x => (x.location, x.format, x.offset)));
        Assert.All(attributes.ToArray(), x => Assert.Equal(0u, x.buffer_slot));
    }

    private static GpuVertexElement[] VertexElements<TVertex>()
        where TVertex : IGpuVertex
    {
        return TVertex.VertexElements.ToArray();
    }

    // Only their layout is used, so their fields are never assigned
#pragma warning disable CS0649

    [GpuVertex]
    private partial struct PositionNormalColorVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Rgba8U Color;
    }

    [GpuVertex]
    private partial struct AllFormatsVertex
    {
        public Rgba8U Color;
        public Vector2 TextureCoordinates;
        public int Index;
        public uint Flags;
        public float Scale;
        public Vector4 Tangent;
        public Rgba32F Tint;
    }

    [GpuVertex]
    [StructLayout(LayoutKind.Explicit)]
    private partial struct ExplicitLayoutVertex
    {
        [FieldOffset(16)]
        public Vector3 Position;

        [FieldOffset(0)]
        public Rgba8U Color;
    }

    private static partial class Container
    {
        [GpuVertex]
        internal readonly partial struct Vertex(Vector2 position, float size)
        {
            private readonly Vector2 _position = position;
            public readonly float Size = size;

            public Vector2 Position => _position;
        }
    }

#pragma warning restore CS0649
}
