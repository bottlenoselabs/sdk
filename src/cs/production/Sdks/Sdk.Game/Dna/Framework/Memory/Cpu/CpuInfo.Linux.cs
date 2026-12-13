// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Text;
using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal partial struct CpuInfo
{
    private const int LinuxPathLength = 128;
    private const int LinuxValueLength = 256;
    private const int LinuxCpuInfoLength = 16384;
    private const int LinuxMaximumCacheCount = 16;

    [SupportedOSPlatform("linux")]
    private void GetOnLinux()
    {
        GetLinuxName();

        Span<byte> path = stackalloc byte[LinuxPathLength];
        Span<byte> value = stackalloc byte[LinuxValueLength];
        Span<byte> intelPerformanceCpus = stackalloc byte[LinuxValueLength];
        var intelLength = LinuxFile.Read("/sys/devices/cpu_core/cpus\0"u8, intelPerformanceCpus);
        var hasIntelPerformanceCpus = intelLength > 0;
        intelPerformanceCpus = intelPerformanceCpus[..Math.Max(intelLength, 0)].TrimEnd("\n "u8);

        var possible = ReadLinuxText("/sys/devices/system/cpu/possible\0"u8, value);
        var lastCpu = possible.IsEmpty ? Environment.ProcessorCount - 1 : GetLastInLinuxList(possible);

        var performanceCpu = 0;
        var highestCapacity = int.MinValue;
        var lowestCapacity = int.MaxValue;
        var highestCapacityCount = 0;
        for (var cpu = 0; cpu <= lastCpu; cpu++)
        {
            var coreCpus = ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/topology/core_cpus_list\0"u8, cpu, 0, value);
            if (coreCpus.IsEmpty)
            {
                coreCpus = ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/topology/thread_siblings_list\0"u8, cpu, 0, value);
            }

            if (coreCpus.IsEmpty || GetFirstInLinuxList(coreCpus) != cpu)
            {
                continue;
            }

            var capacity = hasIntelPerformanceCpus
                ? (IsInLinuxList(intelPerformanceCpus, cpu) ? 1 : 0)
                : ParseLinuxNumber(ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/cpu_capacity\0"u8, cpu, 0, value));
            CoreCount++;
            lowestCapacity = Math.Min(lowestCapacity, capacity);
            if (capacity > highestCapacity)
            {
                highestCapacity = capacity;
                highestCapacityCount = 0;
                performanceCpu = cpu;
            }

            if (capacity == highestCapacity)
            {
                highestCapacityCount++;
            }
        }

        PerformanceCoreCount = highestCapacity > lowestCapacity ? highestCapacityCount : 0;
        GetLinuxCaches(performanceCpu, path, value);
    }

    [SupportedOSPlatform("linux")]
    private void GetLinuxCaches(
        int cpu,
        Span<byte> path,
        Span<byte> value)
    {
        for (var index = 0; index < LinuxMaximumCacheCount; index++)
        {
            var level = ParseLinuxNumber(ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/cache/index{1}/level\0"u8, cpu, index, value));
            if (level == 0)
            {
                break;
            }

            var lineSize = ParseLinuxNumber(ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/cache/index{1}/coherency_line_size\0"u8, cpu, index, value));
            CacheLineSize = Math.Max(CacheLineSize, lineSize);
            var size = ParseLinuxSize(ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/cache/index{1}/size\0"u8, cpu, index, value));
            var type = ReadLinuxCpuText(path, "/sys/devices/system/cpu/cpu{0}/cache/index{1}/type\0"u8, cpu, index, value);
            var isData = type.SequenceEqual("Data"u8);
            var isDataOrUnified = isData || type.SequenceEqual("Unified"u8);
            if (level == 1 && isData)
            {
                L1DataCacheSize = size;
            }
            else if (level == 2 && isDataOrUnified)
            {
                L2CacheSize = size;
            }
            else if (level == 3 && isDataOrUnified)
            {
                L3CacheSize = size;
            }
        }
    }

    [SupportedOSPlatform("linux")]
    private void GetLinuxName()
    {
        Span<byte> text = stackalloc byte[LinuxCpuInfoLength];
        text = ReadLinuxText("/proc/cpuinfo\0"u8, text);
        scoped ReadOnlySpan<byte> model = default;
        while (!text.IsEmpty)
        {
            var end = text.IndexOf((byte)'\n');
            var line = end < 0 ? text : text[..end];
            text = end < 0 ? default : text[(end + 1)..];
            var colon = line.IndexOf((byte)':');
            if (colon < 0)
            {
                continue;
            }

            var key = line[..colon].Trim(" \t"u8);
            if (key.SequenceEqual("model name"u8))
            {
                SetName(line[(colon + 1)..]);
                return;
            }

            if (key.SequenceEqual("Model"u8) && model.IsEmpty)
            {
                model = line[(colon + 1)..];
            }
        }

        SetName(model);
    }

    [SupportedOSPlatform("linux")]
    private static Span<byte> ReadLinuxCpuText(
        Span<byte> path,
        ReadOnlySpan<byte> template,
        int cpu,
        int index,
        Span<byte> destination)
    {
        var noValue = default(MemoryUtf8NoValue);
        var length = MemoryUtf8.Format(path, template, 2, cpu, index, noValue, noValue, out var isWhole);
        return isWhole ? ReadLinuxText(path[..length], destination) : default;
    }

    [SupportedOSPlatform("linux")]
    private static Span<byte> ReadLinuxText(
        ReadOnlySpan<byte> path,
        Span<byte> destination)
    {
        var length = LinuxFile.Read(path, destination);
        return length <= 0 ? default : destination[..length].Trim(" \t\r\n"u8);
    }

    private static int GetFirstInLinuxList(ReadOnlySpan<byte> list)
    {
        return Utf8Parser.TryParse(list, out int first, out _) ? first : -1;
    }

    private static int GetLastInLinuxList(ReadOnlySpan<byte> list)
    {
        var start = list.LastIndexOfAny((byte)',', (byte)'-') + 1;
        return Utf8Parser.TryParse(list[start..], out int last, out _) ? last : Environment.ProcessorCount - 1;
    }

    private static bool IsInLinuxList(
        ReadOnlySpan<byte> list,
        int cpu)
    {
        while (!list.IsEmpty)
        {
            var comma = list.IndexOf((byte)',');
            var range = comma < 0 ? list : list[..comma];
            list = comma < 0 ? default : list[(comma + 1)..];
            var dash = range.IndexOf((byte)'-');
            var first = dash < 0 ? range : range[..dash];
            var last = dash < 0 ? range : range[(dash + 1)..];
            if (Utf8Parser.TryParse(first, out int start, out _) &&
                Utf8Parser.TryParse(last, out int end, out _) &&
                cpu >= start &&
                cpu <= end)
            {
                return true;
            }
        }

        return false;
    }

    private static int ParseLinuxNumber(ReadOnlySpan<byte> text)
    {
        return Utf8Parser.TryParse(text, out int number, out var length) && length == text.Length ? number : 0;
    }

    private static long ParseLinuxSize(ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty)
        {
            return 0;
        }

        var multiplier = text[^1] switch
        {
            (byte)'K' => 1024L,
            (byte)'M' => 1024L * 1024,
            (byte)'G' => 1024L * 1024 * 1024,
            _ => 1L,
        };

        var number = multiplier == 1 ? text : text[..^1];
        return Utf8Parser.TryParse(number, out long size, out var length) && length == number.Length ? size * multiplier : 0;
    }
}
