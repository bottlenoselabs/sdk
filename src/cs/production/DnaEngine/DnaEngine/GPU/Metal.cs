// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class Metal
{
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";
    private const string MetalLibrary = "/System/Library/Frameworks/Metal.framework/Metal";

    private static Result<Functions> _functions;
    private static bool _isLoaded;
    private static nint _measuredDevice;

    public static long MeasureAllocatedMemory(bool isLowPower)
    {
        var loaded = Load();
        if (!loaded.TryGetValue(out var functions))
        {
            return 0;
        }

        if (_measuredDevice == 0)
        {
            _measuredDevice = FindDevice(functions, isLowPower);
        }

        return _measuredDevice == 0 ? 0 : functions.Send(_measuredDevice, "currentAllocatedSize"u8);
    }

    public static nint FindDevice(Functions functions, bool isLowPower)
    {
        if (!isLowPower)
        {
            return functions.CreateSystemDefaultDevice();
        }

        var devices = functions.CopyAllDevices();
        var count = devices == 0 ? 0 : functions.Send(devices, "count"u8);
        nint lowPowerDevice = 0;
        for (nint i = 0; i < count && lowPowerDevice == 0; i++)
        {
            var candidate = functions.Send(devices, "objectAtIndex:"u8, i);
            if (functions.SendIsTrue(candidate, "isLowPower"u8))
            {
                lowPowerDevice = functions.Send(candidate, "retain"u8);
            }
        }

        if (devices != 0)
        {
            functions.Send(devices, "release"u8);
        }

        return lowPowerDevice == 0 ? functions.CreateSystemDefaultDevice() : lowPowerDevice;
    }

    public static Result<Functions> Load()
    {
        if (_isLoaded)
        {
            return _functions;
        }

        _isLoaded = true;
        if (!NativeLibrary.TryLoad(ObjectiveCLibrary, out var objectiveC))
        {
            _functions = new Error(ErrorCode.NativeLibraryMissing, $"'{ObjectiveCLibrary}' couldn't be loaded.");
        }
        else if (!NativeLibrary.TryLoad(MetalLibrary, out var metal))
        {
            _functions = new Error(ErrorCode.NativeLibraryMissing, $"'{MetalLibrary}' couldn't be loaded.");
        }
        else
        {
            _functions = new Functions(objectiveC, metal);
        }

        return _functions;
    }

    public readonly struct Functions
    {
        private readonly delegate* unmanaged<byte*, nint> _getClass;
        private readonly delegate* unmanaged<byte*, nint> _registerSelector;
        private readonly delegate* unmanaged<nint> _pushPool;
        private readonly delegate* unmanaged<nint, void> _popPool;
        private readonly delegate* unmanaged<nint> _createSystemDefaultDevice;
        private readonly delegate* unmanaged<nint> _copyAllDevices;
        private readonly nint _send;

        public Functions(nint objectiveC, nint metal)
        {
            _getClass = (delegate* unmanaged<byte*, nint>)NativeLibrary.GetExport(objectiveC, "objc_getClass");
            _registerSelector = (delegate* unmanaged<byte*, nint>)NativeLibrary.GetExport(objectiveC, "sel_registerName");
            _pushPool = (delegate* unmanaged<nint>)NativeLibrary.GetExport(objectiveC, "objc_autoreleasePoolPush");
            _popPool = (delegate* unmanaged<nint, void>)NativeLibrary.GetExport(objectiveC, "objc_autoreleasePoolPop");
            _send = NativeLibrary.GetExport(objectiveC, "objc_msgSend");
            _createSystemDefaultDevice = (delegate* unmanaged<nint>)NativeLibrary.GetExport(metal, "MTLCreateSystemDefaultDevice");
            _copyAllDevices = (delegate* unmanaged<nint>)NativeLibrary.GetExport(metal, "MTLCopyAllDevices");
        }

        public nint PushPool()
        {
            return _pushPool();
        }

        public void PopPool(nint pool)
        {
            _popPool(pool);
        }

        public nint CreateSystemDefaultDevice()
        {
            return _createSystemDefaultDevice();
        }

        public nint CopyAllDevices()
        {
            return _copyAllDevices();
        }

        public nint GetClass(ReadOnlySpan<byte> name)
        {
            fixed (byte* pointer = name)
            {
                return _getClass(pointer);
            }
        }

        public nint Send(nint receiver, ReadOnlySpan<byte> selector)
        {
            return ((delegate* unmanaged<nint, nint, nint>)_send)(receiver, GetSelector(selector));
        }

        public nint Send(
            nint receiver,
            ReadOnlySpan<byte> selector,
            nint argument)
        {
            return ((delegate* unmanaged<nint, nint, nint, nint>)_send)(receiver, GetSelector(selector), argument);
        }

        public bool SendIsTrue(nint receiver, ReadOnlySpan<byte> selector)
        {
            return ((delegate* unmanaged<nint, nint, byte>)_send)(receiver, GetSelector(selector)) != 0;
        }

        public bool SendIsTrue(
            nint receiver,
            ReadOnlySpan<byte> selector,
            nint argument)
        {
            return ((delegate* unmanaged<nint, nint, nint, byte>)_send)(receiver, GetSelector(selector), argument) != 0;
        }

        public bool SendStart(
            nint manager,
            nint descriptor,
            out nint error)
        {
            var selector = GetSelector("startCaptureWithDescriptor:error:"u8);
            fixed (nint* errorPointer = &error)
            {
                *errorPointer = 0;
                return ((delegate* unmanaged<nint, nint, nint, nint*, byte>)_send)(manager, selector, descriptor, errorPointer) != 0;
            }
        }

        private nint GetSelector(ReadOnlySpan<byte> name)
        {
            fixed (byte* pointer = name)
            {
                return _registerSelector(pointer);
            }
        }
    }
}
