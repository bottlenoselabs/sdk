// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class GpuDeviceOptions : BaseOptions
{
    public GpuShaderFormats ShaderFormats { get; set; }

    public GpuDriver? Driver { get; set; }

    public bool IsDebugMode { get; set; }

    public bool IsLowPowerMode { get; set; }

    public GpuDeviceOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    protected override void OnReset()
    {
        ShaderFormats = GpuShaderFormats.None;
        Driver = null;
        IsDebugMode = false;
        IsLowPowerMode = false;
    }
}
