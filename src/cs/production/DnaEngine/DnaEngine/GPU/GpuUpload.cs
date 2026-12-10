// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal readonly record struct GpuUpload
{
    public long Sequence { get; init; }

    public ReadOnlyMemory<byte> Data { get; init; }

    public int Cost { get; init; }

    public GpuDataBuffer? Buffer { get; init; }

    public int BufferOffset { get; init; }

    public GpuTexture? Texture { get; init; }

    public int Level { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public bool IsGeneratingMipmaps { get; init; }

    public static GpuUpload ToBuffer(
        GpuDataBuffer buffer,
        int offset,
        ReadOnlyMemory<byte> data)
    {
        return new GpuUpload { Buffer = buffer, BufferOffset = offset, Data = data, Cost = data.Length };
    }

    public static GpuUpload ToTexture(
        GpuTexture texture,
        int level,
        (int Width, int Height) size,
        ReadOnlyMemory<byte> data,
        int cost)
    {
        return new GpuUpload
        {
            Texture = texture,
            Level = level,
            Width = size.Width,
            Height = size.Height,
            Data = data,
            Cost = cost
        };
    }

    public static GpuUpload ToMipmaps(GpuTexture texture)
    {
        return new GpuUpload { Texture = texture, IsGeneratingMipmaps = true };
    }
}
