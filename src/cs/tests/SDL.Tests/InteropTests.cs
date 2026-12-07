// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Reflection;
using System.Runtime.InteropServices;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.SDL.Tests;

public sealed class InteropTests
{
    public InteropTests()
    {
        var libraryFileName = OperatingSystem.IsWindows() ? "SDL3.dll" : OperatingSystem.IsMacOS() ? "libSDL3.dylib" : "libSDL3.so";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, libraryFileName)),
            "Needs the native SDL library: run ext/build-sdl.sh");
        Initialize();
    }

    [Fact]
    public void TheLibraryHasTheVersionOfTheBindings()
    {
        Assert.Equal(SDL_VERSION, SDL_GetVersion());
    }

    [Fact]
    public void EveryFunctionIsInTheNativeLibrary()
    {
        // A library that's there but doesn't load is a failure
        var library = NativeLibrary.Load("SDL3", typeof(InteropTests).Assembly, DllImportSearchPath.AssemblyDirectory);
        var names = typeof(Interop).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(static method => method.GetCustomAttribute<LibraryImportAttribute>()?.EntryPoint)
            .OfType<string>()
            .ToArray();

        // As a list of its own, so a failure names the functions
        var missing = names.Where(name => !NativeLibrary.TryGetExport(library, name, out _)).ToArray();

        Assert.True(names.Length > 1000);
        Assert.Empty(missing);
    }
}
