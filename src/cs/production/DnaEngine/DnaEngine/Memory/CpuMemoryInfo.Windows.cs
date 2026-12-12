// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class CpuMemoryInfo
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

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
