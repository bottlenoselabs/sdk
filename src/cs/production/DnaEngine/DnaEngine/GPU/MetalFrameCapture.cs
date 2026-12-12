// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MetalFrameCapture
{
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";
    private const string MetalLibrary = "/System/Library/Frameworks/Metal.framework/Metal";
    private const nint GpuTraceDocument = 2;

    private static Result<Functions> _functions;
    private static bool _isLoaded;

    public static void Allow()
    {
        _ = SDL_setenv_unsafe((CString)"MTL_CAPTURE_ENABLED"u8, (CString)"1"u8, 0);
    }

    public static Result CheckAllowed()
    {
        var loaded = Load();
        if (!loaded.TryGetValue(out var functions))
        {
            return loaded.Error;
        }

        var pool = functions.PushPool();
        var result = FindManager(functions, out _);
        functions.PopPool(pool);
        return result;
    }

    public static Result Start(string path, bool isLowPower)
    {
        var loaded = Load();
        if (!loaded.TryGetValue(out var functions))
        {
            return loaded.Error;
        }

        var pool = functions.PushPool();
        var result = Start(functions, path, isLowPower);
        functions.PopPool(pool);
        return result;
    }

    public static void Stop()
    {
        var loaded = Load();
        if (!loaded.TryGetValue(out var functions))
        {
            return;
        }

        var pool = functions.PushPool();
        if (!FindManager(functions, out var manager).IsError)
        {
            functions.Send(manager, "stopCapture"u8);
        }

        functions.PopPool(pool);
    }

    private static Result Start(
        Functions functions,
        string path,
        bool isLowPower)
    {
        var found = FindManager(functions, out var manager);
        if (found.IsError)
        {
            return found;
        }

        var device = FindDevice(functions, isLowPower);
        if (device == 0)
        {
            return new Error(ErrorCode.NotSupported, "Metal has no device to capture.");
        }

        var descriptor = functions.Send(functions.Send(functions.GetClass("MTLCaptureDescriptor"u8), "alloc"u8), "init"u8);
        var pathText = Marshal.StringToCoTaskMemUTF8(path);
        var pathString = functions.Send(functions.GetClass("NSString"u8), "stringWithUTF8String:"u8, pathText);
        Marshal.FreeCoTaskMem(pathText);
        var url = functions.Send(functions.GetClass("NSURL"u8), "fileURLWithPath:"u8, pathString);
        functions.Send(descriptor, "setCaptureObject:"u8, device);
        functions.Send(descriptor, "setDestination:"u8, GpuTraceDocument);
        functions.Send(descriptor, "setOutputURL:"u8, url);

        var isStarted = functions.SendStart(manager, descriptor, out var error);
        functions.Send(descriptor, "release"u8);
        functions.Send(device, "release"u8);
        if (isStarted)
        {
            return Result.Success;
        }

        var description = error == 0 ? 0 : functions.Send(functions.Send(error, "localizedDescription"u8), "UTF8String"u8);
        var message = description == 0 ? "Metal didn't say why." : Marshal.PtrToStringUTF8(description);
        return new Error(ErrorCode.NativeFunctionFailed, $"Metal didn't start the capture. {message}");
    }

    private static Result FindManager(Functions functions, out nint manager)
    {
        var managerClass = functions.GetClass("MTLCaptureManager"u8);
        manager = managerClass == 0 ? 0 : functions.Send(managerClass, "sharedCaptureManager"u8);
        if (manager == 0)
        {
            return new Error(ErrorCode.NotSupported, "This macOS has no Metal capture manager.");
        }

        return functions.SendIsTrue(manager, "supportsDestination:"u8, GpuTraceDocument)
            ? Result.Success
            : new Error(
                ErrorCode.NotSupported,
                "Metal doesn't allow captures in this process. It allows them when the app's Info.plist has MetalCaptureEnabled, or on macOS 14 and later when the environment variable MTL_CAPTURE_ENABLED is 1 before the game's first window.");
    }

    private static nint FindDevice(Functions functions, bool isLowPower)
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

    private static Result<Functions> Load()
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

    private readonly struct Functions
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
