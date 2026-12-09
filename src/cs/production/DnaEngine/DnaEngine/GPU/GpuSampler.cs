// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuSampler : GpuResource<SDL_GPUSampler>
{
    internal GpuSampler(GpuDevice device, SDL_GPUSampler* handle)
        : base(device, handle)
    {
    }
}
