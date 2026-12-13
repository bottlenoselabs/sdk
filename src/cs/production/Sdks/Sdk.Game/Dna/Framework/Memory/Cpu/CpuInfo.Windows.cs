// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal unsafe partial struct CpuInfo
{
    private const int RelationProcessorCore = 0;
    private const int RelationCache = 2;
    private const int RelationAll = 0xffff;
    private const int CacheUnified = 0;
    private const int CacheData = 2;

    private const int EntryHeaderSize = 8;

    [SupportedOSPlatform("windows")]
    private void GetOnWindows()
    {
        Name = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string)?.Trim();
        var length = GetLogicalProcessorInformationLength();
        if (length == 0)
        {
            return;
        }

        var buffer = new byte[length];
        fixed (byte* start = buffer)
        {
            if (!GetLogicalProcessorInformationEx(RelationAll, start, &length))
            {
                return;
            }
        }

        var highestClass = -1;
        var lowestClass = int.MaxValue;
        var highestClassCount = 0;
        var entries = buffer.AsSpan(0, (int)Math.Min(length, (uint)buffer.Length));
        while (entries.Length >= EntryHeaderSize)
        {
            var relationship = BinaryPrimitives.ReadInt32LittleEndian(entries);
            var size = BinaryPrimitives.ReadInt32LittleEndian(entries[sizeof(int)..]);
            if (size < EntryHeaderSize || size > entries.Length)
            {
                break;
            }

            var entry = entries[EntryHeaderSize..size];
            switch (relationship)
            {
                case RelationProcessorCore when entry.Length >= 2:
                    CoreCount++;
                    int efficiencyClass = entry[1];
                    if (efficiencyClass > highestClass)
                    {
                        highestClass = efficiencyClass;
                        highestClassCount = 0;
                    }

                    if (efficiencyClass == highestClass)
                    {
                        highestClassCount++;
                    }

                    lowestClass = Math.Min(lowestClass, efficiencyClass);
                    break;

                case RelationCache when entry.Length >= 12:
                    var level = entry[0];
                    var lineSize = BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]);
                    var cacheSize = BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
                    var type = BinaryPrimitives.ReadInt32LittleEndian(entry[8..]);
                    CacheLineSize = Math.Max(CacheLineSize, lineSize);
                    if (level == 1 && type == CacheData)
                    {
                        L1DataCacheSize = Math.Max(L1DataCacheSize, cacheSize);
                    }
                    else if (level == 2 && type is CacheData or CacheUnified)
                    {
                        L2CacheSize = Math.Max(L2CacheSize, cacheSize);
                    }
                    else if (level == 3 && type is CacheData or CacheUnified)
                    {
                        L3CacheSize = Math.Max(L3CacheSize, cacheSize);
                    }

                    break;
            }

            entries = entries[size..];
        }

        PerformanceCoreCount = highestClass > lowestClass ? highestClassCount : 0;
    }

    private static uint GetLogicalProcessorInformationLength()
    {
        uint length = 0;
        _ = GetLogicalProcessorInformationEx(RelationAll, null, &length);
        return length;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetLogicalProcessorInformationEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLogicalProcessorInformationEx(
        int relationship,
        byte* buffer,
        uint* length);
}
