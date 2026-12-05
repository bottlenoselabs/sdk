// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

// ReSharper disable once CheckNamespace
namespace bottlenoselabs.SDL.Ttf;

public static partial class Interop
{
    private static readonly Lock InitializeLock = new();
    private static IntPtr _library;

    /// <summary>
    ///     Attempts to load the native SDL_ttf library, and SDL, from the application's folder. Call it before any other function,
    ///     also before <see cref="TTF_Init" />.
    /// </summary>
    /// <returns><c>true</c> if the library is loaded; otherwise, <c>false</c>, and calling any other function fails.</returns>
    public static bool TryInitialize()
    {
        lock (InitializeLock)
        {
            if (_library != IntPtr.Zero)
            {
                return true;
            }

            SDL.Interop.Initialize();

            // .NET doesn't look in the application's folder on every operating system by itself
            var assembly = typeof(Interop).Assembly;
            if (!NativeLibrary.TryLoad(LibraryName, assembly, DllImportSearchPath.AssemblyDirectory, out _library))
            {
                return false;
            }

            NativeLibrary.SetDllImportResolver(assembly, static (name, _, _) => name == LibraryName ? _library : IntPtr.Zero);
            return true;
        }
    }
}
