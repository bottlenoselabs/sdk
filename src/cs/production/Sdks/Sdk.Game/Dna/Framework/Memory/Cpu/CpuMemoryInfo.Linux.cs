// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Text;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

public partial record struct CpuMemoryInfo
{
    private const int LinuxMemoryInfoMaximumSize = 8192;

    private static SafeFileHandle? _linuxMemoryInfo;

    internal static long GetLinuxMemoryInfoValue(ReadOnlySpan<byte> text, ReadOnlySpan<byte> key)
    {
        while (!text.IsEmpty)
        {
            var end = text.IndexOf((byte)'\n');
            var line = end < 0 ? text : text[..end];
            text = end < 0 ? default : text[(end + 1)..];
            if (!line.StartsWith(key))
            {
                continue;
            }

            var value = line[key.Length..].TrimStart((byte)' ');
            if (!Utf8Parser.TryParse(value, out long number, out var length))
            {
                return 0;
            }

            return value[length..].TrimStart((byte)' ').StartsWith("kB"u8) ? number * 1024 : number;
        }

        return 0;
    }

    [SupportedOSPlatform("linux")]
    private void GetOnLinux()
    {
        try
        {
            _linuxMemoryInfo = File.OpenHandle("/proc/meminfo");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        Span<byte> text = stackalloc byte[LinuxMemoryInfoMaximumSize];
        text = text[..ReadLinuxMemoryInfo(text)];
        TotalRam = GetLinuxMemoryInfoValue(text, "MemTotal:"u8);
        LargePageSize = GetLinuxMemoryInfoValue(text, "Hugepagesize:"u8);
    }

    [SupportedOSPlatform("linux")]
    private static long GetAvailableRamOnLinux()
    {
        Span<byte> text = stackalloc byte[LinuxMemoryInfoMaximumSize];
        return GetLinuxMemoryInfoValue(text[..ReadLinuxMemoryInfo(text)], "MemAvailable:"u8);
    }

    private static int ReadLinuxMemoryInfo(Span<byte> text)
    {
        if (_linuxMemoryInfo == null)
        {
            return 0;
        }

        try
        {
            return RandomAccess.Read(_linuxMemoryInfo, text, fileOffset: 0);
        }
        catch (IOException)
        {
            return 0;
        }
    }
}
