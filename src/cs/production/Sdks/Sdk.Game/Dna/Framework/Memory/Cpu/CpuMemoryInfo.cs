// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

[PublicAPI]
public partial record struct CpuMemoryInfo
{
    private const int DefaultCacheLineSize = 64;
    private const long Megabyte = 1024 * 1024;

    private CpuMemoryInfo(CpuInfo cpu)
    {
        CacheLineSize = cpu.CacheLineSize > 0 ? cpu.CacheLineSize : DefaultCacheLineSize;
        L1DataCacheSize = cpu.L1DataCacheSize;
        L2CacheSize = cpu.L2CacheSize;
        L3CacheSize = cpu.L3CacheSize;
        PageSize = Environment.SystemPageSize;
        if (OperatingSystem.IsMacOS())
        {
            TotalRam = CpuInfo.GetSysctlNumber("hw.memsize");
        }
        else if (OperatingSystem.IsWindows())
        {
            GetOnWindows();
        }
        else if (OperatingSystem.IsLinux())
        {
            GetOnLinux();
        }

        if (TotalRam <= 0)
        {
            TotalRam = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        }
    }

    public static CpuMemoryInfo Current { get; } = new(CpuInfo.Current);

    public int CacheLineSize { get; }

    public long L1DataCacheSize { get; }

    public long L2CacheSize { get; }

    public long L3CacheSize { get; }

    public int PageSize { get; }

    public long LargePageSize { get; private set; }

    public long TotalRam { get; private set; }

    public long GetAvailableRam()
    {
        long available = 0;
        if (OperatingSystem.IsMacOS())
        {
            available = GetAvailableRamOnMacOS();
        }
        else if (OperatingSystem.IsWindows())
        {
            available = GetAvailableRamOnWindows();
        }
        else if (OperatingSystem.IsLinux())
        {
            available = GetAvailableRamOnLinux();
        }

        return available > 0 ? Math.Min(available, TotalRam) : TotalRam;
    }

    public override string ToString()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"CPU memory: {TotalRam / Megabyte} MB of RAM, {GetAvailableRam() / Megabyte} MB available; pages of {PageSize / 1024} KB{(LargePageSize > 0 ? $" and large pages of {LargePageSize / 1024} KB" : string.Empty)}; cache lines of {CacheLineSize} bytes");
    }
}
