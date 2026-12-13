// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;
using System.Text;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal unsafe partial struct CpuInfo
{
    private const int MaximumSysctlTextLength = 1024;

    [SupportedOSPlatform("macos")]
    private void GetOnMacOS()
    {
        Name = GetSysctlText("machdep.cpu.brand_string");
        CoreCount = (int)GetSysctlNumber("hw.physicalcpu");
        CacheLineSize = (int)GetSysctlNumber("hw.cachelinesize");

        if (GetSysctlNumber("hw.nperflevels") > 1)
        {
            PerformanceCoreCount = (int)GetSysctlNumber("hw.perflevel0.physicalcpu");
            L1DataCacheSize = GetSysctlNumber("hw.perflevel0.l1dcachesize");
            L2CacheSize = GetSysctlNumber("hw.perflevel0.l2cachesize");
            L3CacheSize = GetSysctlNumber("hw.perflevel0.l3cachesize");
        }
        else
        {
            L1DataCacheSize = GetSysctlNumber("hw.l1dcachesize");
            L2CacheSize = GetSysctlNumber("hw.l2cachesize");
            L3CacheSize = GetSysctlNumber("hw.l3cachesize");
        }
    }

    internal static long GetSysctlNumber(string name)
    {
        long value = 0;
        var size = (nuint)sizeof(long);
        return SysctlByName(name, &value, &size, null, 0) == 0 ? value : 0;
    }

    private static string? GetSysctlText(string name)
    {
        var size = GetSysctlSize(name);
        if (size == 0 || size > MaximumSysctlTextLength)
        {
            return null;
        }

        var bytes = stackalloc byte[(int)size];
        if (SysctlByName(name, bytes, &size, null, 0) != 0)
        {
            return null;
        }

        var text = new ReadOnlySpan<byte>(bytes, (int)size);
        var end = text.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? text : text[..end]).Trim();
    }

    private static nuint GetSysctlSize(string name)
    {
        nuint size = 0;
        return SysctlByName(name, null, &size, null, 0) == 0 ? size : 0;
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "sysctlbyname", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SysctlByName(
        string name,
        void* value,
        nuint* size,
        void* newValue,
        nuint newSize);
}
