// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal unsafe partial struct CpuInfo
{
    private const int MaximumSysctlTextLength = 1024;

    internal static long GetSysctlNumber(ReadOnlySpan<byte> name)
    {
        long value = 0;
        var size = (nuint)sizeof(long);
        fixed (byte* nameBytes = name)
        {
            return SysctlByName(nameBytes, &value, &size, null, 0) == 0 ? value : 0;
        }
    }

    [SupportedOSPlatform("macos")]
    private void GetOnMacOS()
    {
        GetSysctlName("machdep.cpu.brand_string\0"u8);
        CoreCount = (int)GetSysctlNumber("hw.physicalcpu\0"u8);
        CacheLineSize = (int)GetSysctlNumber("hw.cachelinesize\0"u8);

        if (GetSysctlNumber("hw.nperflevels\0"u8) > 1)
        {
            PerformanceCoreCount = (int)GetSysctlNumber("hw.perflevel0.physicalcpu\0"u8);
            L1DataCacheSize = GetSysctlNumber("hw.perflevel0.l1dcachesize\0"u8);
            L2CacheSize = GetSysctlNumber("hw.perflevel0.l2cachesize\0"u8);
            L3CacheSize = GetSysctlNumber("hw.perflevel0.l3cachesize\0"u8);
        }
        else
        {
            L1DataCacheSize = GetSysctlNumber("hw.l1dcachesize\0"u8);
            L2CacheSize = GetSysctlNumber("hw.l2cachesize\0"u8);
            L3CacheSize = GetSysctlNumber("hw.l3cachesize\0"u8);
        }
    }

    private void GetSysctlName(ReadOnlySpan<byte> name)
    {
        fixed (byte* nameBytes = name)
        {
            var size = GetSysctlSize(nameBytes);
            if (size == 0 || size > MaximumSysctlTextLength)
            {
                return;
            }

            var text = stackalloc byte[(int)size];
            if (SysctlByName(nameBytes, text, &size, null, 0) != 0)
            {
                return;
            }

            var bytes = new ReadOnlySpan<byte>(text, (int)size);
            var end = bytes.IndexOf((byte)0);
            SetName(end < 0 ? bytes : bytes[..end]);
        }
    }

    private static nuint GetSysctlSize(byte* name)
    {
        nuint size = 0;
        return SysctlByName(name, null, &size, null, 0) == 0 ? size : 0;
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "sysctlbyname")]
    private static partial int SysctlByName(
        byte* name,
        void* value,
        nuint* size,
        void* newValue,
        nuint newSize);
}
