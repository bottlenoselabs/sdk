// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal partial struct CpuInfo
{
    public static CpuInfo Current { get; } = Get();

    public string? Name { get; private set; }

    public int LogicalProcessorCount { get; private set; }

    public int CoreCount { get; private set; }

    public int PerformanceCoreCount { get; private set; }

    public int CacheLineSize { get; private set; }

    public long L1DataCacheSize { get; private set; }

    public long L2CacheSize { get; private set; }

    public long L3CacheSize { get; private set; }

    public override string ToString()
    {
        var text = new StringBuilder();
        var invariant = CultureInfo.InvariantCulture;
        text.Append(invariant, $"{Name ?? "a CPU"} ({RuntimeInformation.ProcessArchitecture}), with {CoreCount} cores");
        if (PerformanceCoreCount > 0)
        {
            text.Append(invariant, $": {PerformanceCoreCount} for performance and {CoreCount - PerformanceCoreCount} for efficiency");
        }

        text.Append(invariant, $", and {LogicalProcessorCount} logical processors");
        if (CacheLineSize > 0)
        {
            text.Append(invariant, $"; cache lines of {CacheLineSize} bytes");
        }

        if (L1DataCacheSize > 0 || L2CacheSize > 0)
        {
            text.Append(PerformanceCoreCount > 0 ? "; a performance core's caches: " : "; a core's caches: ");
            text.Append(invariant, $"{ToKilobytes(L1DataCacheSize)} KB of L1 data and {ToKilobytes(L2CacheSize)} KB of L2");
            if (L3CacheSize > 0)
            {
                text.Append(invariant, $", and {ToKilobytes(L3CacheSize)} KB of L3");
            }
        }

        return text.ToString();
    }

    private static long ToKilobytes(long size)
    {
        return size / 1024;
    }

    private static CpuInfo Get()
    {
        var cpu = new CpuInfo();
        if (OperatingSystem.IsMacOS())
        {
            cpu.GetOnMacOS();
        }
        else if (OperatingSystem.IsWindows())
        {
            cpu.GetOnWindows();
        }
        else if (OperatingSystem.IsLinux())
        {
            cpu.GetOnLinux();
        }

        cpu.LogicalProcessorCount = Environment.ProcessorCount;
        cpu.CoreCount = cpu.CoreCount <= 0 ? cpu.LogicalProcessorCount : Math.Min(cpu.CoreCount, cpu.LogicalProcessorCount);
        cpu.PerformanceCoreCount = cpu.PerformanceCoreCount >= cpu.CoreCount ? 0 : Math.Max(cpu.PerformanceCoreCount, 0);
        return cpu;
    }
}
