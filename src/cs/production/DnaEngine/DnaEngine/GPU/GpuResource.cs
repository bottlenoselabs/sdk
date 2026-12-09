// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuResource<T> : NativeHandleTyped<T>
    where T : unmanaged
{
    public GpuDevice Device { get; private set; }

    internal unsafe GpuResource(GpuDevice device, T* handle)
        : base(handle)
    {
        Device = device;
    }
}
