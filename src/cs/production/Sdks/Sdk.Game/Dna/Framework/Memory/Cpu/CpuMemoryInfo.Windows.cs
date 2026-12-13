// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

public unsafe partial record struct CpuMemoryInfo
{
    [SupportedOSPlatform("windows")]
    private void GetOnWindows()
    {
        LargePageSize = (long)GetLargePageMinimum();
        var status = GetMemoryStatus();
        TotalRam = (long)status.TotalPhys;
    }

    [SupportedOSPlatform("windows")]
    private static long GetAvailableRamOnWindows()
    {
        return (long)GetMemoryStatus().AvailPhys;
    }

    private static MemoryStatusEx GetMemoryStatus()
    {
        var status = new MemoryStatusEx { Length = (uint)sizeof(MemoryStatusEx) };
        return GlobalMemoryStatusEx(&status) ? status : default;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetLargePageMinimum")]
    private static partial nuint GetLargePageMinimum();

    [LibraryImport("kernel32.dll", EntryPoint = "GlobalMemoryStatusEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(MemoryStatusEx* status);
}
