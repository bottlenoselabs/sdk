// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuSamplerOptions : BaseOptions
{
    public GpuSamplerFilterMode MagnificationFilterMode { get; set; }

    public GpuSamplerFilterMode MinificationFilterMode { get; set; }

    public GpuSamplerMipmapMode MipMapMode { get; set; }

    public GpuSamplerAddressMode AddressModeU { get; set; }

    public GpuSamplerAddressMode AddressModeV { get; set; }

    public GpuSamplerAddressMode AddressModeW { get; set; }

    public float MaximumAnisotropy { get; set; }

    public float MinimumLevelOfDetailClamp { get; set; }

    public float MaximumLevelOfDetailClamp { get; set; }

    public bool IsEnabledAnisotropy;

    public bool IsEnabledDepthCompare { get; set; }

    public GpuCompareOp DepthCompareOp { get; set; }

    public GpuSamplerOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    protected override void OnReset()
    {
        MagnificationFilterMode = GpuSamplerFilterMode.Nearest;
        MinificationFilterMode = GpuSamplerFilterMode.Nearest;
        MipMapMode = GpuSamplerMipmapMode.Nearest;
        AddressModeU = GpuSamplerAddressMode.Repeat;
        AddressModeV = GpuSamplerAddressMode.Repeat;
        AddressModeW = GpuSamplerAddressMode.Repeat;
        MaximumAnisotropy = 1;
        MinimumLevelOfDetailClamp = 0.0f;
        MaximumLevelOfDetailClamp = float.MaxValue;
        IsEnabledAnisotropy = false;
        IsEnabledDepthCompare = false;
        DepthCompareOp = GpuCompareOp.Invalid;
    }
}
