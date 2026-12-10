// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct GpuTextureFormatSupport
{
    internal GpuTextureFormatSupport(ulong decompressedFormats)
    {
        DecompressedFormats = decompressedFormats;
    }

    internal ulong DecompressedFormats { get; }

    internal static ulong GetBit(TextureFileFormat format)
    {
        return 1UL << (int)format;
    }

    internal bool IsDecompressed(TextureFileFormat format)
    {
        return (DecompressedFormats & GetBit(format)) != 0;
    }
}
