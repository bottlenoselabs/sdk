// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

public unsafe partial struct CpuMemoryInfo
{
    private const int HostVmInfo64 = 4;

    [SupportedOSPlatform("macos")]
    private readonly long GetAvailableRamOnMacOS()
    {
        VmStatistics64 statistics;
        var count = (uint)(sizeof(VmStatistics64) / sizeof(uint));
        if (HostStatistics64(MachHostSelf(), HostVmInfo64, &statistics, &count) != 0)
        {
            return 0;
        }

        var pageCount = (long)statistics.FreeCount + statistics.InactiveCount + statistics.PurgeableCount + statistics.SpeculativeCount;
        return pageCount * PageSize;
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "mach_host_self")]
    private static partial uint MachHostSelf();

    [LibraryImport("libSystem.dylib", EntryPoint = "host_statistics64")]
    private static partial int HostStatistics64(
        uint host,
        int flavor,
        VmStatistics64* statistics,
        uint* count);
}
