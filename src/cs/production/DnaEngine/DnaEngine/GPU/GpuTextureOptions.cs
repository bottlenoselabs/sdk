// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuTextureOptions : BaseOptions
{
    public string? Name { get; set; }

    public GpuTextureType Type { get; set; }

    public GpuTextureFormat Format { get; set; }

    public GpuTextureUsages Usage { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int LayersCountOrDepth { get; set; }

    public int MipmapLevelsCount { get; set; }

    public int SamplesCount { get; set; }

    public GpuTextureOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    protected override void OnReset()
    {
        Name = null;
        Type = GpuTextureType.TwoDimensional;
        Format = GpuTextureFormat.Invalid;
        Usage = GpuTextureUsages.None;
        Width = 1;
        Height = 1;
        LayersCountOrDepth = 1;
        MipmapLevelsCount = 0;
        SamplesCount = 0;
    }
}
