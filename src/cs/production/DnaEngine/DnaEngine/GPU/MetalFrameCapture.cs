// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MetalFrameCapture
{
    private const nint GpuTraceDocument = 2;

    public static void Allow()
    {
        _ = SDL_setenv_unsafe((CString)"MTL_CAPTURE_ENABLED"u8, (CString)"1"u8, 0);
    }

    public static Result CheckAllowed()
    {
        var loaded = Metal.Load();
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
        var loaded = Metal.Load();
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
        var loaded = Metal.Load();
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
        Metal.Functions functions,
        string path,
        bool isLowPower)
    {
        var found = FindManager(functions, out var manager);
        if (found.IsError)
        {
            return found;
        }

        var device = Metal.FindDevice(functions, isLowPower);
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

    private static Result FindManager(Metal.Functions functions, out nint manager)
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
}
