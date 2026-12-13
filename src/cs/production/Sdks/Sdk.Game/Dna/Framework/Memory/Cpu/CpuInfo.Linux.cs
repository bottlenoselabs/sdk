// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal partial struct CpuInfo
{
    private const string LinuxCpuDirectory = "/sys/devices/system/cpu";

    private const string LinuxIntelPerformanceCpus = "/sys/devices/cpu_core/cpus";

    [SupportedOSPlatform("linux")]
    private void GetOnLinux()
    {
        Name = GetLinuxCpuName();

        var intelPerformanceCpus = ReadLinuxFile(LinuxIntelPerformanceCpus);
        var coreCapacities = new Dictionary<string, int>(StringComparer.Ordinal);
        var performanceCpu = 0;
        var highestCapacity = int.MinValue;
        foreach (var directory in EnumerateLinuxCpuDirectories())
        {
            var cpu = int.Parse(Path.GetFileName(directory).AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture);
            var coreCpus = ReadLinuxFile(Path.Combine(directory, "topology", "core_cpus_list")) ??
                ReadLinuxFile(Path.Combine(directory, "topology", "thread_siblings_list"));
            if (coreCpus == null)
            {
                continue;
            }

            var capacity = intelPerformanceCpus != null
                ? (IsInLinuxList(intelPerformanceCpus, cpu) ? 1 : 0)
                : int.TryParse(ReadLinuxFile(Path.Combine(directory, "cpu_capacity")), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                    ? value
                    : 0;
            coreCapacities[coreCpus] = capacity;
            if (capacity > highestCapacity)
            {
                highestCapacity = capacity;
                performanceCpu = cpu;
            }
        }

        CoreCount = coreCapacities.Count;
        if (CoreCount > 0 && coreCapacities.Values.Min() < highestCapacity)
        {
            PerformanceCoreCount = coreCapacities.Values.Count(capacity => capacity == highestCapacity);
        }

        GetLinuxCaches(Path.Combine(LinuxCpuDirectory, string.Create(CultureInfo.InvariantCulture, $"cpu{performanceCpu}"), "cache"));
    }

    private static IEnumerable<string> EnumerateLinuxCpuDirectories()
    {
        try
        {
            return Directory.GetDirectories(LinuxCpuDirectory, "cpu*")
                .Where(static directory => Path.GetFileName(directory).AsSpan(3) is { Length: > 0 } number && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void GetLinuxCaches(string directory)
    {
        string[] cacheDirectories;
        try
        {
            cacheDirectories = Directory.GetDirectories(directory, "index*");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var cacheDirectory in cacheDirectories)
        {
            var level = ReadLinuxFile(Path.Combine(cacheDirectory, "level"));
            var type = ReadLinuxFile(Path.Combine(cacheDirectory, "type"));
            var size = ParseLinuxSize(ReadLinuxFile(Path.Combine(cacheDirectory, "size")));
            if (int.TryParse(ReadLinuxFile(Path.Combine(cacheDirectory, "coherency_line_size")), NumberStyles.None, CultureInfo.InvariantCulture, out var lineSize))
            {
                CacheLineSize = Math.Max(CacheLineSize, lineSize);
            }

            if (level == "1" && type == "Data")
            {
                L1DataCacheSize = size;
            }
            else if (level == "2" && type is "Data" or "Unified")
            {
                L2CacheSize = size;
            }
            else if (level == "3" && type is "Data" or "Unified")
            {
                L3CacheSize = size;
            }
        }
    }

    private static string? GetLinuxCpuName()
    {
        var cpuInfo = ReadLinuxFile("/proc/cpuinfo");
        if (cpuInfo == null)
        {
            return null;
        }

        string? model = null;
        foreach (var line in cpuInfo.Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                continue;
            }

            var key = line.AsSpan(0, colon).Trim();
            if (key.SequenceEqual("model name"))
            {
                return line[(colon + 1)..].Trim();
            }

            if (key.SequenceEqual("Model"))
            {
                model ??= line[(colon + 1)..].Trim();
            }
        }

        return model;
    }

    private static bool IsInLinuxList(string list, int cpu)
    {
        foreach (var range in list.Split(','))
        {
            var dash = range.IndexOf('-', StringComparison.Ordinal);
            var first = dash < 0 ? range : range[..dash];
            var last = dash < 0 ? range : range[(dash + 1)..];
            if (int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var start) &&
                int.TryParse(last, NumberStyles.None, CultureInfo.InvariantCulture, out var end) &&
                cpu >= start &&
                cpu <= end)
            {
                return true;
            }
        }

        return false;
    }

    private static long ParseLinuxSize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var multiplier = text[^1] switch
        {
            'K' => 1024L,
            'M' => 1024L * 1024,
            'G' => 1024L * 1024 * 1024,
            _ => 1L
        };

        var number = multiplier == 1 ? text : text[..^1];
        return long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var size) ? size * multiplier : 0;
    }

    private static string? ReadLinuxFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
