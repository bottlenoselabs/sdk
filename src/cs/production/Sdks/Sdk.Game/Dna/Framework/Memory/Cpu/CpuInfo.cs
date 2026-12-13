// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal partial struct CpuInfo : IUtf8SpanFormattable
{
    private static readonly CpuInfo _current = new(Environment.ProcessorCount);

    private CpuInfoName _name;
    private int _nameLength;

    private CpuInfo(int logicalProcessorCount)
    {
        if (OperatingSystem.IsMacOS())
        {
            GetOnMacOS();
        }
        else if (OperatingSystem.IsWindows())
        {
            GetOnWindows();
        }
        else if (OperatingSystem.IsLinux())
        {
            GetOnLinux();
        }

        LogicalProcessorCount = logicalProcessorCount;
        CoreCount = CoreCount <= 0 ? LogicalProcessorCount : Math.Min(CoreCount, LogicalProcessorCount);
        PerformanceCoreCount = PerformanceCoreCount >= CoreCount ? 0 : Math.Max(PerformanceCoreCount, 0);
    }

    public static ref readonly CpuInfo Current => ref _current;

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> Name => ((ReadOnlySpan<byte>)_name)[.._nameLength];

    public int LogicalProcessorCount { get; private set; }

    public int CoreCount { get; private set; }

    public int PerformanceCoreCount { get; private set; }

    public int CacheLineSize { get; private set; }

    public long L1DataCacheSize { get; private set; }

    public long L2CacheSize { get; private set; }

    public long L3CacheSize { get; private set; }

    public readonly bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        var noValue = default(MemoryUtf8NoValue);
        var name = new MemoryUtf8Text(_nameLength > 0 ? Name : "a CPU"u8);
        var architecture = new MemoryUtf8Text(GetArchitectureName());
        bytesWritten = MemoryUtf8.Format(utf8Destination, "{0} ({1}), with {2} cores"u8, 3, name, architecture, CoreCount, noValue, out var isWhole);
        if (isWhole && PerformanceCoreCount > 0)
        {
            bytesWritten += MemoryUtf8.Format(utf8Destination[bytesWritten..], ": {0} for performance and {1} for efficiency"u8, 2, PerformanceCoreCount, CoreCount - PerformanceCoreCount, noValue, noValue, out isWhole);
        }

        if (isWhole)
        {
            bytesWritten += MemoryUtf8.Format(utf8Destination[bytesWritten..], ", and {0} logical processors"u8, 1, LogicalProcessorCount, noValue, noValue, noValue, out isWhole);
        }

        if (isWhole && CacheLineSize > 0)
        {
            bytesWritten += MemoryUtf8.Format(utf8Destination[bytesWritten..], "; cache lines of {0} bytes"u8, 1, CacheLineSize, noValue, noValue, noValue, out isWhole);
        }

        if (isWhole && (L1DataCacheSize > 0 || L2CacheSize > 0))
        {
            var template = L3CacheSize > 0
                ? "; {3} caches: {0} KB of L1 data and {1} KB of L2, and {2} KB of L3"u8
                : "; {3} caches: {0} KB of L1 data and {1} KB of L2"u8;
            var core = new MemoryUtf8Text(PerformanceCoreCount > 0 ? "a performance core's"u8 : "a core's"u8);
            bytesWritten += MemoryUtf8.Format(utf8Destination[bytesWritten..], template, 4, ToKilobytes(L1DataCacheSize), ToKilobytes(L2CacheSize), ToKilobytes(L3CacheSize), core, out isWhole);
        }

        return isWhole;
    }

    private static ReadOnlySpan<byte> GetArchitectureName()
    {
        return RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "X64"u8,
            Architecture.X86 => "X86"u8,
            Architecture.Arm64 => "Arm64"u8,
            Architecture.Arm => "Arm"u8,
            _ => "another architecture"u8,
        };
    }

    private static long ToKilobytes(long size)
    {
        return size / 1024;
    }

    private void SetName(ReadOnlySpan<byte> name)
    {
        _nameLength = MemoryUtf8.Write(name.Trim(" \t\r\n\0"u8), _name, out _);
    }
}
