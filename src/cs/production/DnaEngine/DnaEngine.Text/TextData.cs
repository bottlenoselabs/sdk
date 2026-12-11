// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

// ReSharper disable InconsistentNaming
namespace bottlenoselabs.DnaEngine.Text;

internal static class TextData
{
    public const int DrawCommandCopy = 2;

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

        [FieldOffset(72)]
        public int num_clusters;

        [FieldOffset(80)]
        public TTF_SubString* clusters;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public unsafe struct TTF_DrawOperation
    {
        [FieldOffset(0)]
        public int cmd;

        [FieldOffset(4)]
        public int text_offset;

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
