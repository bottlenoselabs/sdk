// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

[PublicAPI]
public partial struct CpuMemoryInfo : IEquatable<CpuMemoryInfo>, IUtf8SpanFormattable
{
    private const int DefaultCacheLineSize = 64;
    private const long Megabyte = 1024 * 1024;

    private CpuMemoryInfo(in CpuInfo cpu)
    {
        CacheLineSize = cpu.CacheLineSize > 0 ? cpu.CacheLineSize : DefaultCacheLineSize;
        L1DataCacheSize = cpu.L1DataCacheSize;
        L2CacheSize = cpu.L2CacheSize;
        L3CacheSize = cpu.L3CacheSize;
        PageSize = Environment.SystemPageSize;
        if (OperatingSystem.IsMacOS())
        {
            TotalRam = CpuInfo.GetSysctlNumber("hw.memsize\0"u8);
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

    public static CpuMemoryInfo Current { get; } = new(in CpuInfo.Current);

    public int CacheLineSize { get; }

    public long L1DataCacheSize { get; }

    public long L2CacheSize { get; }

    public long L3CacheSize { get; }

    public int PageSize { get; }

    public long LargePageSize { get; private set; }

    public long TotalRam { get; private set; }

    public readonly long GetAvailableRam()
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

    public readonly bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        var template = LargePageSize > 0
            ? "CPU memory: {0} MB of RAM, {1} MB available; pages of {2} KB and large pages of {4} KB; cache lines of {3} bytes"u8
            : "CPU memory: {0} MB of RAM, {1} MB available; pages of {2} KB; cache lines of {3} bytes"u8;
        bytesWritten = MemoryUtf8.Format(
            utf8Destination,
            template,
            5,
            TotalRam / Megabyte,
            GetAvailableRam() / Megabyte,
            PageSize / 1024,
            CacheLineSize,
            LargePageSize / 1024,
            default(MemoryUtf8NoValue),
            out var isWhole);
        return isWhole;
    }

    public static bool operator ==(in CpuMemoryInfo left, in CpuMemoryInfo right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in CpuMemoryInfo left, in CpuMemoryInfo right)
    {
        return !left.IsEqualTo(in right);
    }

    public readonly bool Equals(CpuMemoryInfo other)
    {
        return IsEqualTo(in other);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CpuMemoryInfo other && IsEqualTo(in other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(CacheLineSize, L1DataCacheSize, L2CacheSize, L3CacheSize, PageSize, LargePageSize, TotalRam);
    }

    private readonly bool IsEqualTo(in CpuMemoryInfo other)
    {
        return CacheLineSize == other.CacheLineSize
            && L1DataCacheSize == other.L1DataCacheSize
            && L2CacheSize == other.L2CacheSize
            && L3CacheSize == other.L3CacheSize
            && PageSize == other.PageSize
            && LargePageSize == other.LargePageSize
            && TotalRam == other.TotalRam;
    }
}
