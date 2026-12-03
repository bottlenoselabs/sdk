// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Diorama;

/// <summary>
///     How much memory the game has on the GPU. SDL can't tell, so this asks the operating system; only macOS for now.
/// </summary>
internal static unsafe partial class GpuMemory
{
    // The same one as SDL's: Metal has one object for each GPU
    private static readonly nint MetalDevice = OperatingSystem.IsMacOS() ? MTLCreateSystemDefaultDevice() : 0;
    private static readonly nint CurrentAllocatedSize = OperatingSystem.IsMacOS() ? GetSelector("currentAllocatedSize"u8) : 0;

    public static bool IsMeasured => MetalDevice != 0;

    /// <summary>
    ///     Gets the size in bytes of all buffers and textures that the game has now, also SDL's own; 0 if it can't be measured.
    /// </summary>
    public static long Measure()
    {
        return IsMeasured ? (long)SendMessage(MetalDevice, CurrentAllocatedSize) : 0;
    }

    private static nint GetSelector(ReadOnlySpan<byte> name)
    {
        fixed (byte* pointer = name)
        {
            return RegisterSelector(pointer);
        }
    }

    [LibraryImport("/System/Library/Frameworks/Metal.framework/Metal")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial nint MTLCreateSystemDefaultDevice();

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "sel_registerName")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial nint RegisterSelector(byte* name);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial nuint SendMessage(nint target, nint selector);
}
