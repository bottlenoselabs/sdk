// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class CpuMemoryInfo
{
    private const int HostVmInfo64 = 4;

    [SupportedOSPlatform("macos")]
    private long GetAvailableRamOnMacOS()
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

    [StructLayout(LayoutKind.Sequential)]
    private struct VmStatistics64
    {
        public uint FreeCount;
        public uint ActiveCount;
        public uint InactiveCount;
        public uint WireCount;
        public ulong ZeroFillCount;
        public ulong Reactivations;
        public ulong Pageins;
        public ulong Pageouts;
        public ulong Faults;
        public ulong CowFaults;
        public ulong Lookups;
        public ulong Hits;
        public ulong Purges;
        public uint PurgeableCount;
        public uint SpeculativeCount;
        public ulong Decompressions;
        public ulong Compressions;
        public ulong Swapins;
        public ulong Swapouts;
        public uint CompressorPageCount;
        public uint ThrottledCount;
        public uint ExternalPageCount;
        public uint InternalPageCount;
        public ulong TotalUncompressedPagesInCompressor;
    }
}
