// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Cpu;

internal static unsafe partial class LinuxFile
{
    public const int None = -1;

    private const int ReadOnlyFlag = 0;

    [SupportedOSPlatform("linux")]
    public static int Open(ReadOnlySpan<byte> path)
    {
        fixed (byte* pathBytes = path)
        {
            return OpenFile(pathBytes, ReadOnlyFlag);
        }
    }

    [SupportedOSPlatform("linux")]
    public static int Read(
        int descriptor,
        Span<byte> destination)
    {
        if (descriptor == None)
        {
            return None;
        }

        var length = 0;
        fixed (byte* start = destination)
        {
            while (length < destination.Length)
            {
                var count = ReadFile(descriptor, start + length, destination.Length - length, length);
                if (count <= 0)
                {
                    return count < 0 && length == 0 ? None : length;
                }

                length += (int)count;
            }
        }

        return length;
    }

    [SupportedOSPlatform("linux")]
    public static int Read(
        ReadOnlySpan<byte> path,
        Span<byte> destination)
    {
        var descriptor = Open(path);
        if (descriptor == None)
        {
            return None;
        }

        var length = Read(descriptor, destination);
        _ = CloseFile(descriptor);
        return length;
    }

    [LibraryImport("libc", EntryPoint = "open")]
    private static partial int OpenFile(
        byte* path,
        int flags);

    [LibraryImport("libc", EntryPoint = "pread")]
    private static partial nint ReadFile(
        int descriptor,
        byte* buffer,
        nint count,
        long offset);

    [LibraryImport("libc", EntryPoint = "close")]
    private static partial int CloseFile(int descriptor);
}
