// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Gpu;

public readonly partial record struct GpuMemoryInfo
{
    private const string MetalLibrary = "/System/Library/Frameworks/Metal.framework/Metal";
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";

    private static nint CurrentAllocatedSizeSelector { get; } = OperatingSystem.IsMacOS() ? RegisterSelector("currentAllocatedSize") : 0;

    [SupportedOSPlatform("macos")]
    private static void ReadOnMacOS(ref GpuMemoryState state)
    {
        state.MetalDevice = CreateSystemDefaultDevice();
        if (state.MetalDevice == 0)
        {
            return;
        }

        state.IsUnified = SendBool(state.MetalDevice, RegisterSelector("hasUnifiedMemory")) ? 1 : 0;
        state.Budget = (long)SendUInt64(state.MetalDevice, RegisterSelector("recommendedMaxWorkingSetSize"));
    }

    [SupportedOSPlatform("macos")]
    private static long GetUsedOnMacOS()
    {
        var device = _state.MetalDevice;
        return device == 0 ? 0 : (long)SendUInt64(device, CurrentAllocatedSizeSelector);
    }

    [LibraryImport(MetalLibrary, EntryPoint = "MTLCreateSystemDefaultDevice")]
    private static partial nint CreateSystemDefaultDevice();

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RegisterSelector(string name);

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool SendBool(nint receiver, nint selector);

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static partial ulong SendUInt64(nint receiver, nint selector);
}
