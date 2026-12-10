// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public partial class Application
{
    // ReSharper disable once InconsistentNaming
    internal static Application? _current;

    public static Application Current => _current!;

    internal static Dictionary<int, Window> WindowsById = new();

    internal static Result Initialize(Application application)
    {
        var app = Interlocked.CompareExchange(ref _current, application, null);
        if (app != null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Application.Run runs one application at a time, and another one is running.");
            }

            return new Error(ErrorCode.NotSupported, "Another application is running.");
        }

        _current = application;

        SDL.Interop.Initialize();

        application.Platform = GetNativePlatform();
        NativeLog.Initialize(application._loggerFactory, application._sdlLogLevel);
        return Result.Success;
    }

    private static Platform GetNativePlatform()
    {
        var platformCString = SDL_GetPlatform();
        if (platformCString.IsNull)
        {
            _ = Error.NativeFunctionFailed(nameof(SDL_GetPlatform));
            return Platform.Unknown;
        }

        var platformString = CString.ToString(platformCString);
        if (platformString.StartsWith("unknown", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.Unknown;
        }

        if (platformString.Equals("windows", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.Windows;
        }

        if (platformString.Equals("macos", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.macOS;
        }

        if (platformString.Equals("linux", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.Linux;
        }

        if (platformString.Equals("ios", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.iOS;
        }

        if (platformString.Equals("android", StringComparison.OrdinalIgnoreCase))
        {
            return Platform.Android;
        }

        return Platform.Unknown;
    }
}
