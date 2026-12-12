// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class GpuDevice
{
    public bool CanMeasureMemory => Driver == GpuDriver.Metal && OperatingSystem.IsMacOS();

    public long MeasureMemory()
    {
        return CanMeasureMemory ? Metal.MeasureAllocatedMemory(_isLowPowerMode) : 0;
    }
}
