// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

// ReSharper disable InconsistentNaming
namespace bottlenoselabs.DnaEngine.Text;

// What SDL_textengine.h has of TTF_Text: where SDL_ttf put each glyph. The bindings leave it out, because c2ffi takes these structs from
// SDL_ttf.h, which only names them. These are the fields that text uses, with the offsets that SDL_textengine.h gives them on every
// platform this package is for: 64-bit, where Windows, macOS and Linux lay them out alike
internal static class TextData
{
    // TTF_DrawCommand
    public const int DrawCommandCopy = 2;

    // struct TTF_TextData, up to its draw operations
    [StructLayout(LayoutKind.Explicit, Size = 112)]
    public unsafe struct TTF_TextData
    {
        [FieldOffset(48)]
        public int w;

        [FieldOffset(52)]
        public int h;

        [FieldOffset(56)]
        public int num_ops;

        [FieldOffset(64)]
        public TTF_DrawOperation* ops;
    }

    // union TTF_DrawOperation, with its TTF_CopyOperation: SDL_ttf has a glyph's bitmap copied from src, a part of it, to dst
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public unsafe struct TTF_DrawOperation
    {
        [FieldOffset(0)]
        public int cmd;

        [FieldOffset(8)]
        public TTF_Font* glyph_font;

        [FieldOffset(16)]
        public uint glyph_index;

        [FieldOffset(20)]
        public SDL_Rect src;

        [FieldOffset(36)]
        public SDL_Rect dst;
    }
}
