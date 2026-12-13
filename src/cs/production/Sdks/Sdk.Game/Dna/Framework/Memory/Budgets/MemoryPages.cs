// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Budgets;

internal static unsafe partial class MemoryPages
{
    private const int ProtectNone = 0;
    private const int ProtectReadWrite = 3;
    private const int MapPrivate = 0x2;
    private const int MapFixed = 0x10;
    private const int MapAnonymousMacOS = 0x1000;
    private const int MapAnonymousLinux = 0x20;
    private const int MapNoReserveLinux = 0x4000;
    private const uint WindowsReserve = 0x2000;
    private const uint WindowsCommit = 0x1000;
    private const uint WindowsDecommit = 0x4000;
    private const uint WindowsRelease = 0x8000;
    private const uint WindowsNoAccess = 0x01;
    private const uint WindowsReadWrite = 0x04;

    private static readonly int MapAnonymous = OperatingSystem.IsMacOS() ? MapAnonymousMacOS : MapAnonymousLinux | MapNoReserveLinux;

    public static int PageSize { get; } = Environment.SystemPageSize;

    public static nuint RoundUp(nuint size)
    {
        var mask = (nuint)PageSize - 1;
        return (size + mask) & ~mask;
    }

    public static byte* Reserve(nuint size)
    {
        if (OperatingSystem.IsWindows())
        {
            return (byte*)VirtualAlloc(null, size, WindowsReserve, WindowsNoAccess);
        }

        var address = Map(null, size, ProtectNone, MapPrivate | MapAnonymous, -1, 0);
        return address == (void*)-1 ? null : (byte*)address;
    }

    public static bool Commit(byte* address, nuint size)
    {
        if (OperatingSystem.IsWindows())
        {
            return VirtualAlloc(address, size, WindowsCommit, WindowsReadWrite) != null;
        }

        return Protect(address, size, ProtectReadWrite) == 0;
    }

    public static void Decommit(byte* address, nuint size)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = VirtualFree(address, size, WindowsDecommit);
            return;
        }

        _ = Map(address, size, ProtectNone, MapPrivate | MapAnonymous | MapFixed, -1, 0);
    }

    public static void Release(byte* address, nuint size)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = VirtualFree(address, 0, WindowsRelease);
            return;
        }

        _ = Unmap(address, size);
    }

    private static void* Map(
        void* address,
        nuint size,
        int protection,
        int flags,
        int file,
        long offset)
    {
        return OperatingSystem.IsMacOS() ? MapMacOS(address, size, protection, flags, file, offset) : MapLinux(address, size, protection, flags, file, offset);
    }

    private static int Protect(
        void* address,
        nuint size,
        int protection)
    {
        return OperatingSystem.IsMacOS() ? ProtectMacOS(address, size, protection) : ProtectLinux(address, size, protection);
    }

    private static int Unmap(void* address, nuint size)
    {
        return OperatingSystem.IsMacOS() ? UnmapMacOS(address, size) : UnmapLinux(address, size);
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "mmap")]
    private static partial void* MapMacOS(
        void* address,
        nuint size,
        int protection,
        int flags,
        int file,
        long offset);

    [LibraryImport("libSystem.dylib", EntryPoint = "mprotect")]
    private static partial int ProtectMacOS(
        void* address,
        nuint size,
        int protection);

    [LibraryImport("libSystem.dylib", EntryPoint = "munmap")]
    private static partial int UnmapMacOS(void* address, nuint size);

    [LibraryImport("libc", EntryPoint = "mmap")]
    private static partial void* MapLinux(
        void* address,
        nuint size,
        int protection,
        int flags,
        int file,
        long offset);

    [LibraryImport("libc", EntryPoint = "mprotect")]
    private static partial int ProtectLinux(
        void* address,
        nuint size,
        int protection);

    [LibraryImport("libc", EntryPoint = "munmap")]
    private static partial int UnmapLinux(void* address, nuint size);

    [LibraryImport("kernel32.dll", EntryPoint = "VirtualAlloc")]
    private static partial void* VirtualAlloc(
        void* address,
        nuint size,
        uint allocationType,
        uint protection);

    [LibraryImport("kernel32.dll", EntryPoint = "VirtualFree")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualFree(
        void* address,
        nuint size,
        uint freeType);
}
