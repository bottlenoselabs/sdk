// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

// ReSharper disable once CheckNamespace
namespace bottlenoselabs.ImGui;

public static unsafe partial class Interop
{
    private static readonly Lock InitializeLock = new();
    private static IntPtr _library;

    public static bool TryInitialize()
    {
        lock (InitializeLock)
        {
            if (_library != IntPtr.Zero)
            {
                return true;
            }

            var assembly = typeof(Interop).Assembly;
            if (!NativeLibrary.TryLoad(LibraryName, assembly, DllImportSearchPath.AssemblyDirectory, out _library))
            {
                return false;
            }

            NativeLibrary.SetDllImportResolver(assembly, static (name, _, _) => name == LibraryName ? _library : IntPtr.Zero);
            return true;
        }
    }

    public partial struct ImFontGlyph
    {
        public readonly bool Colored => (PackedBits & 1) != 0;

        public readonly bool Visible => ((PackedBits >> 1) & 1) != 0;

        public readonly int SourceIdx => (int)((PackedBits >> 2) & 0xF);

        public readonly int Codepoint => (int)(PackedBits >> 6);
    }
}
