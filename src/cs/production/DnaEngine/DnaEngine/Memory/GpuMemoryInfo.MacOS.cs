// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.Versioning;

namespace bottlenoselabs.DnaEngine;

public sealed partial class GpuMemoryInfo
{
    private const string MetalLibrary = "/System/Library/Frameworks/Metal.framework/Metal";
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";

    private nint _metalDevice;

    [SupportedOSPlatform("macos")]
    private void GetOnMacOS()
    {
        _metalDevice = CreateSystemDefaultDevice();
        if (_metalDevice == 0)
        {
            return;
        }

        IsUnified = SendBool(_metalDevice, RegisterSelector("hasUnifiedMemory"));
        Budget = (long)SendUInt64(_metalDevice, RegisterSelector("recommendedMaxWorkingSetSize"));
    }

    [SupportedOSPlatform("macos")]
    private long GetUsedOnMacOS()
    {
        return _metalDevice == 0 ? 0 : (long)SendUInt64(_metalDevice, CurrentAllocatedSizeSelector);
    }

    private static nint CurrentAllocatedSizeSelector { get; } = OperatingSystem.IsMacOS() ? RegisterSelector("currentAllocatedSize") : 0;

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
