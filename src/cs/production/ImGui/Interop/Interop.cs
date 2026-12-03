// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

// ReSharper disable once CheckNamespace
namespace bottlenoselabs.ImGui;

public static unsafe partial class Interop
{
    private static readonly Lock InitializeLock = new();
    private static IntPtr _library;

    /// <summary>
    ///     Attempts to load the native ImGui library, from the application's folder. Call it before any other function.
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

    // In C these are a bitfield, which the generated code has as one integer
    public partial struct ImFontGlyph
    {
        /// <summary>
        ///     Gets a value indicating whether the glyph has its own colors, such as an emoji, and shouldn't be tinted.
        /// </summary>
        public readonly bool Colored => (PackedBits & 1) != 0;

        /// <summary>
        ///     Gets a value indicating whether the glyph has any pixels. A space doesn't.
        /// </summary>
        public readonly bool Visible => ((PackedBits >> 1) & 1) != 0;

        /// <summary>
        ///     Gets the index of the font source the glyph is from.
        /// </summary>
        public readonly int SourceIdx => (int)((PackedBits >> 2) & 0xF);

        /// <summary>
        ///     Gets the glyph's Unicode code point.
        /// </summary>
        public readonly int Codepoint => (int)(PackedBits >> 6);
    }
}
