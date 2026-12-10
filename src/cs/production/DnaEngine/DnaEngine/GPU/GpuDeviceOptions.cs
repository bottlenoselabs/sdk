// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class GpuDeviceOptions : BaseOptions
{
    public const int DefaultUploadBytesPerFrame = 32 * 1024 * 1024;

    public GpuShaderFormats ShaderFormats { get; set; }

    public GpuDriver? Driver { get; set; }

    public bool IsDebugMode { get; set; }

    public bool IsLowPowerMode { get; set; }

    public int UploadBytesPerFrame { get; set; } = DefaultUploadBytesPerFrame;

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
        UploadBytesPerFrame = DefaultUploadBytesPerFrame;
    }
}
