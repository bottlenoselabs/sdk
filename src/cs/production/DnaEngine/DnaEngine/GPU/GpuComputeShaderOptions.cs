// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuComputeShaderOptions : GpuBaseShaderOptions
{
    public int SamplerCount { get; set; }

    public int ReadOnlyStorageTexturesCount { get; set; }

    public int ReadOnlyStorageBuffersCount { get; set; }

    public int ReadWriteStorageTexturesCount { get; set; }

    public int ReadWriteStorageBuffersCount { get; set; }

    public int UniformBuffersCount { get; set; }

    public int ThreadsXCount { get; set; }

    public int ThreadsYCount { get; set; }

    public int ThreadsZCount { get; set; }

    public GpuComputeShaderOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    protected override void OnReset()
    {
        base.OnReset();

        SamplerCount = 0;
        ReadOnlyStorageTexturesCount = 0;
        ReadOnlyStorageBuffersCount = 0;
        ReadWriteStorageTexturesCount = 0;
        ReadWriteStorageBuffersCount = 0;
        UniformBuffersCount = 0;
        ThreadsXCount = 0;
        ThreadsYCount = 0;
        ThreadsZCount = 0;
    }
}
