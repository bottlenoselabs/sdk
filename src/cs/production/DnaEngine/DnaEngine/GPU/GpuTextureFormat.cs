// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// ReSharper disable InconsistentNaming
#pragma warning disable CA1707

/// <summary>
///     Defines how the elements of a <see cref="GpuTexture" /> (texels) are encoded and organized.
/// </summary>
[PublicAPI]
public enum GpuTextureFormat
{
    /// <summary>
    ///     Invalid texture format.
    /// </summary>
    Invalid = 0,

    /// <summary>
    ///     Only alpha, with 8 bits, from 0 to 1.
    /// </summary>
    A8_UNORM = 1,

    /// <summary>
    ///     Only red, with 8 bits, from 0 to 1.
    /// </summary>
    R8_UNORM = 2,

    /// <summary>
    ///     Red and green with 8 bits each, from 0 to 1.
    /// </summary>
    R8G8_UNORM = 3,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, from 0 to 1.
    /// </summary>
    R8G8B8A8_UNORM = 4,

    /// <summary>
    ///     Only red, with 16 bits, from 0 to 1.
    /// </summary>
    R16_UNORM = 5,

    /// <summary>
    ///     Red and green with 16 bits each, from 0 to 1.
    /// </summary>
    R16G16_UNORM = 6,

    /// <summary>
    ///     Red, green, blue and alpha with 16 bits each, from 0 to 1.
    /// </summary>
    R16G16B16A16_UNORM = 7,

    /// <summary>
    ///     Red with 10, green with 10, blue with 10 and alpha with 2 bits, from 0 to 1.
    /// </summary>
    R10G10B10A2_UNORM = 8,

    /// <summary>
    ///     Blue with 5, green with 6 and red with 5 bits, from 0 to 1.
    /// </summary>
    B5G6R5_UNORM = 9,

    /// <summary>
    ///     Blue with 5, green with 5, red with 5 and alpha with 1 bits, from 0 to 1.
    /// </summary>
    B5G5R5A1_UNORM = 10,

    /// <summary>
    ///     Blue, green, red and alpha with 4 bits each, from 0 to 1.
    /// </summary>
    B4G4R4A4_UNORM = 11,

    /// <summary>
    ///     Blue, green, red and alpha with 8 bits each, from 0 to 1.
    /// </summary>
    B8G8R8A8_UNORM = 12,

    /// <summary>
    ///     Red, green and blue, and alpha that is only 0 or 1. Compressed with BC1, in blocks of 4 by 4 pixels with 8 bytes.
    /// </summary>
    BC1_RGBA_UNORM = 13,

    /// <summary>
    ///     Red, green and blue, and alpha with 16 steps. Compressed with BC2, in blocks of 4 by 4 pixels with 16 bytes.
    /// </summary>
    BC2_RGBA_UNORM = 14,

    /// <summary>
    ///     Red, green and blue, and smooth alpha. Compressed with BC3, in blocks of 4 by 4 pixels with 16 bytes.
    /// </summary>
    BC3_RGBA_UNORM = 15,

    /// <summary>
    ///     Only red, such as for a height. Compressed with BC4, in blocks of 4 by 4 pixels with 8 bytes.
    /// </summary>
    BC4_R_UNORM = 16,

    /// <summary>
    ///     Red and green, such as for a normal map. Compressed with BC5, in blocks of 4 by 4 pixels with 16 bytes.
    /// </summary>
    BC5_RG_UNORM = 17,

    /// <summary>
    ///     Red, green, blue and alpha, in a better quality than BC1 to BC3. Compressed with BC7, in blocks of 4 by 4 pixels with 16 bytes.
    /// </summary>
    BC7_RGBA_UNORM = 18,

    /// <summary>
    ///     Red, green and blue in HDR, as floating point numbers. Compressed with BC6H, in blocks of 4 by 4 pixels with 16 bytes.
    /// </summary>
    BC6H_RGB_FLOAT = 19,

    /// <summary>
    ///     Red, green and blue in HDR, as floating point numbers that can't be negative. Compressed with BC6H, in blocks of 4 by 4 pixels with 16
    ///     bytes.
    /// </summary>
    BC6H_RGB_UFLOAT = 20,

    /// <summary>
    ///     Only red, with 8 bits, from -1 to 1.
    /// </summary>
    R8_SNORM = 21,

    /// <summary>
    ///     Red and green with 8 bits each, from -1 to 1.
    /// </summary>
    R8G8_SNORM = 22,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, from -1 to 1.
    /// </summary>
    R8G8B8A8_SNORM = 23,

    /// <summary>
    ///     Only red, with 16 bits, from -1 to 1.
    /// </summary>
    R16_SNORM = 24,

    /// <summary>
    ///     Red and green with 16 bits each, from -1 to 1.
    /// </summary>
    R16G16_SNORM = 25,

    /// <summary>
    ///     Red, green, blue and alpha with 16 bits each, from -1 to 1.
    /// </summary>
    R16G16B16A16_SNORM = 26,

    /// <summary>
    ///     Only red, with 16 bits, as floating point numbers.
    /// </summary>
    R16_FLOAT = 27,

    /// <summary>
    ///     Red and green with 16 bits each, as floating point numbers.
    /// </summary>
    R16G16_FLOAT = 28,

    /// <summary>
    ///     Red, green, blue and alpha with 16 bits each, as floating point numbers.
    /// </summary>
    R16G16B16A16_FLOAT = 29,

    /// <summary>
    ///     Only red, with 32 bits, as floating point numbers.
    /// </summary>
    R32_FLOAT = 30,

    /// <summary>
    ///     Red and green with 32 bits each, as floating point numbers.
    /// </summary>
    R32G32_FLOAT = 31,

    /// <summary>
    ///     Red, green, blue and alpha with 32 bits each, as floating point numbers.
    /// </summary>
    R32G32B32A32_FLOAT = 32,

    /// <summary>
    ///     Red with 11, green with 11 and blue with 10 bits, as floating point numbers that can't be negative.
    /// </summary>
    R11G11B10_UFLOAT = 33,

    /// <summary>
    ///     Only red, with 8 bits, as whole numbers without a sign.
    /// </summary>
    R8_UINT = 34,

    /// <summary>
    ///     Red and green with 8 bits each, as whole numbers without a sign.
    /// </summary>
    R8G8_UINT = 35,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, as whole numbers without a sign.
    /// </summary>
    R8G8B8A8_UINT = 36,

    /// <summary>
    ///     Only red, with 16 bits, as whole numbers without a sign.
    /// </summary>
    R16_UINT = 37,

    /// <summary>
    ///     Red and green with 16 bits each, as whole numbers without a sign.
    /// </summary>
    R16G16_UINT = 38,

    /// <summary>
    ///     Red, green, blue and alpha with 16 bits each, as whole numbers without a sign.
    /// </summary>
    R16G16B16A16_UINT = 39,

    /// <summary>
    ///     Only red, with 32 bits, as whole numbers without a sign.
    /// </summary>
    R32_UINT = 40,

    /// <summary>
    ///     Red and green with 32 bits each, as whole numbers without a sign.
    /// </summary>
    R32G32_UINT = 41,

    /// <summary>
    ///     Red, green, blue and alpha with 32 bits each, as whole numbers without a sign.
    /// </summary>
    R32G32B32A32_UINT = 42,

    /// <summary>
    ///     Only red, with 8 bits, as whole numbers with a sign.
    /// </summary>
    R8_INT = 43,

    /// <summary>
    ///     Red and green with 8 bits each, as whole numbers with a sign.
    /// </summary>
    R8G8_INT = 44,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, as whole numbers with a sign.
    /// </summary>
    R8G8B8A8_INT = 45,

    /// <summary>
    ///     Only red, with 16 bits, as whole numbers with a sign.
    /// </summary>
    R16_INT = 46,

    /// <summary>
    ///     Red and green with 16 bits each, as whole numbers with a sign.
    /// </summary>
    R16G16_INT = 47,

    /// <summary>
    ///     Red, green, blue and alpha with 16 bits each, as whole numbers with a sign.
    /// </summary>
    R16G16B16A16_INT = 48,

    /// <summary>
    ///     Only red, with 32 bits, as whole numbers with a sign.
    /// </summary>
    R32_INT = 49,

    /// <summary>
    ///     Red and green with 32 bits each, as whole numbers with a sign.
    /// </summary>
    R32G32_INT = 50,

    /// <summary>
    ///     Red, green, blue and alpha with 32 bits each, as whole numbers with a sign.
    /// </summary>
    R32G32B32A32_INT = 51,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, from 0 to 1. The colors are in sRGB: the GPU makes them linear when a shader reads them,
    ///     and changes them back when it draws.
    /// </summary>
    R8G8B8A8_UNORM_SRGB = 52,

    /// <summary>
    ///     Blue, green, red and alpha with 8 bits each, from 0 to 1. The colors are in sRGB: the GPU makes them linear when a shader reads them,
    ///     and changes them back when it draws.
    /// </summary>
    B8G8R8A8_UNORM_SRGB = 53,

    /// <summary>
    ///     Red, green and blue, and alpha that is only 0 or 1. Compressed with BC1, in blocks of 4 by 4 pixels with 8 bytes. The colors are in
    ///     sRGB: the GPU makes them linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    BC1_RGBA_UNORM_SRGB = 54,

    /// <summary>
    ///     Red, green and blue, and alpha with 16 steps. Compressed with BC2, in blocks of 4 by 4 pixels with 16 bytes. The colors are in sRGB: the
    ///     GPU makes them linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    BC2_RGBA_UNORM_SRGB = 55,

    /// <summary>
    ///     Red, green and blue, and smooth alpha. Compressed with BC3, in blocks of 4 by 4 pixels with 16 bytes. The colors are in sRGB: the GPU
    ///     makes them linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    BC3_RGBA_UNORM_SRGB = 56,

    /// <summary>
    ///     Red, green, blue and alpha, in a better quality than BC1 to BC3. Compressed with BC7, in blocks of 4 by 4 pixels with 16 bytes. The
    ///     colors are in sRGB: the GPU makes them linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    BC7_RGBA_UNORM_SRGB = 57,

    /// <summary>
    ///     Depth with 16 bits, from 0 to 1.
    /// </summary>
    D16_UNORM = 58,

    /// <summary>
    ///     Depth with 24 bits, from 0 to 1. Each GPU has this or <see cref="D32_FLOAT" />, but not always both.
    /// </summary>
    D24_UNORM = 59,

    /// <summary>
    ///     Depth with 32 bits, as a floating point number. Each GPU has this or <see cref="D24_UNORM" />, but not always both.
    /// </summary>
    D32_FLOAT = 60,

    /// <summary>
    ///     Depth with 24 bits, from 0 to 1, and stencil with 8 bits. Each GPU has this or <see cref="D32_FLOAT_S8_UINT" />, but not always both.
    /// </summary>
    D24_UNORM_S8_UINT = 61,

    /// <summary>
    ///     Depth with 32 bits, as a floating point number, and stencil with 8 bits. Each GPU has this or <see cref="D24_UNORM_S8_UINT" />, but not
    ///     always both.
    /// </summary>
    D32_FLOAT_S8_UINT = 62,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 4 by 4 pixels with 16 bytes: 8 bits for each pixel.
    /// </summary>
    ASTC_4x4_UNORM = 63,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 4 pixels with 16 bytes: 6.4 bits for each pixel.
    /// </summary>
    ASTC_5x4_UNORM = 64,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 5 pixels with 16 bytes: 5.12 bits for each pixel.
    /// </summary>
    ASTC_5x5_UNORM = 65,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 5 pixels with 16 bytes: 4.27 bits for each pixel.
    /// </summary>
    ASTC_6x5_UNORM = 66,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 6 pixels with 16 bytes: 3.56 bits for each pixel.
    /// </summary>
    ASTC_6x6_UNORM = 67,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 5 pixels with 16 bytes: 3.2 bits for each pixel.
    /// </summary>
    ASTC_8x5_UNORM = 68,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 6 pixels with 16 bytes: 2.67 bits for each pixel.
    /// </summary>
    ASTC_8x6_UNORM = 69,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 8 pixels with 16 bytes: 2 bits for each pixel.
    /// </summary>
    ASTC_8x8_UNORM = 70,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 5 pixels with 16 bytes: 2.56 bits for each pixel.
    /// </summary>
    ASTC_10x5_UNORM = 71,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 6 pixels with 16 bytes: 2.13 bits for each pixel.
    /// </summary>
    ASTC_10x6_UNORM = 72,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 8 pixels with 16 bytes: 1.6 bits for each pixel.
    /// </summary>
    ASTC_10x8_UNORM = 73,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 10 pixels with 16 bytes: 1.28 bits for each pixel.
    /// </summary>
    ASTC_10x10_UNORM = 74,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 10 pixels with 16 bytes: 1.07 bits for each pixel.
    /// </summary>
    ASTC_12x10_UNORM = 75,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 12 pixels with 16 bytes: 0.89 bits for each pixel.
    /// </summary>
    ASTC_12x12_UNORM = 76,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 4 by 4 pixels with 16 bytes: 8 bits for each pixel. The colors are in sRGB: the GPU makes them linear
    ///     when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_4x4_UNORM_SRGB = 77,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 4 pixels with 16 bytes: 6.4 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_5x4_UNORM_SRGB = 78,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 5 pixels with 16 bytes: 5.12 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_5x5_UNORM_SRGB = 79,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 5 pixels with 16 bytes: 4.27 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_6x5_UNORM_SRGB = 80,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 6 pixels with 16 bytes: 3.56 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_6x6_UNORM_SRGB = 81,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 5 pixels with 16 bytes: 3.2 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_8x5_UNORM_SRGB = 82,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 6 pixels with 16 bytes: 2.67 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_8x6_UNORM_SRGB = 83,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 8 pixels with 16 bytes: 2 bits for each pixel. The colors are in sRGB: the GPU makes them linear
    ///     when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_8x8_UNORM_SRGB = 84,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 5 pixels with 16 bytes: 2.56 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_10x5_UNORM_SRGB = 85,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 6 pixels with 16 bytes: 2.13 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_10x6_UNORM_SRGB = 86,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 8 pixels with 16 bytes: 1.6 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_10x8_UNORM_SRGB = 87,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 10 pixels with 16 bytes: 1.28 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_10x10_UNORM_SRGB = 88,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 10 pixels with 16 bytes: 1.07 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_12x10_UNORM_SRGB = 89,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 12 pixels with 16 bytes: 0.89 bits for each pixel. The colors are in sRGB: the GPU makes them
    ///     linear when a shader reads them, and changes them back when it draws.
    /// </summary>
    ASTC_12x12_UNORM_SRGB = 90,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 4 by 4 pixels with 16 bytes: 8 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_4x4_FLOAT = 91,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 4 pixels with 16 bytes: 6.4 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_5x4_FLOAT = 92,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 5 by 5 pixels with 16 bytes: 5.12 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_5x5_FLOAT = 93,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 5 pixels with 16 bytes: 4.27 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_6x5_FLOAT = 94,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 6 by 6 pixels with 16 bytes: 3.56 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_6x6_FLOAT = 95,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 5 pixels with 16 bytes: 3.2 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_8x5_FLOAT = 96,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 6 pixels with 16 bytes: 2.67 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_8x6_FLOAT = 97,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 8 by 8 pixels with 16 bytes: 2 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_8x8_FLOAT = 98,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 5 pixels with 16 bytes: 2.56 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_10x5_FLOAT = 99,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 6 pixels with 16 bytes: 2.13 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_10x6_FLOAT = 100,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 8 pixels with 16 bytes: 1.6 bits for each pixel. It has HDR colors, as floating point numbers.
    /// </summary>
    ASTC_10x8_FLOAT = 101,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 10 by 10 pixels with 16 bytes: 1.28 bits for each pixel. It has HDR colors, as floating point
    ///     numbers.
    /// </summary>
    ASTC_10x10_FLOAT = 102,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 10 pixels with 16 bytes: 1.07 bits for each pixel. It has HDR colors, as floating point
    ///     numbers.
    /// </summary>
    ASTC_12x10_FLOAT = 103,

    /// <summary>
    ///     Compressed with ASTC, in blocks of 12 by 12 pixels with 16 bytes: 0.89 bits for each pixel. It has HDR colors, as floating point
    ///     numbers.
    /// </summary>
    ASTC_12x12_FLOAT = 104
}
