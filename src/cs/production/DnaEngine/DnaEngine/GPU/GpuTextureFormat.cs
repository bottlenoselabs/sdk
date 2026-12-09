// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// ReSharper disable InconsistentNaming
#pragma warning disable CA1707

[PublicAPI]
public enum GpuTextureFormat
{
    Invalid = 0,

    A8_UNORM = 1,

    R8_UNORM = 2,

    R8G8_UNORM = 3,

    R8G8B8A8_UNORM = 4,

    R16_UNORM = 5,

    R16G16_UNORM = 6,

    R16G16B16A16_UNORM = 7,

    R10G10B10A2_UNORM = 8,

    B5G6R5_UNORM = 9,

    B5G5R5A1_UNORM = 10,

    B4G4R4A4_UNORM = 11,

    B8G8R8A8_UNORM = 12,

    BC1_RGBA_UNORM = 13,

    BC2_RGBA_UNORM = 14,

    BC3_RGBA_UNORM = 15,

    BC4_R_UNORM = 16,

    BC5_RG_UNORM = 17,

    BC7_RGBA_UNORM = 18,

    BC6H_RGB_FLOAT = 19,

    BC6H_RGB_UFLOAT = 20,

    R8_SNORM = 21,

    R8G8_SNORM = 22,

    R8G8B8A8_SNORM = 23,

    R16_SNORM = 24,

    R16G16_SNORM = 25,

    R16G16B16A16_SNORM = 26,

    R16_FLOAT = 27,

    R16G16_FLOAT = 28,

    R16G16B16A16_FLOAT = 29,

    R32_FLOAT = 30,

    R32G32_FLOAT = 31,

    R32G32B32A32_FLOAT = 32,

    R11G11B10_UFLOAT = 33,

    R8_UINT = 34,

    R8G8_UINT = 35,

    R8G8B8A8_UINT = 36,

    R16_UINT = 37,

    R16G16_UINT = 38,

    R16G16B16A16_UINT = 39,

    R32_UINT = 40,

    R32G32_UINT = 41,

    R32G32B32A32_UINT = 42,

    R8_INT = 43,

    R8G8_INT = 44,

    R8G8B8A8_INT = 45,

    R16_INT = 46,

    R16G16_INT = 47,

    R16G16B16A16_INT = 48,

    R32_INT = 49,

    R32G32_INT = 50,

    R32G32B32A32_INT = 51,

    R8G8B8A8_UNORM_SRGB = 52,

    B8G8R8A8_UNORM_SRGB = 53,

    BC1_RGBA_UNORM_SRGB = 54,

    BC2_RGBA_UNORM_SRGB = 55,

    BC3_RGBA_UNORM_SRGB = 56,

    BC7_RGBA_UNORM_SRGB = 57,

    D16_UNORM = 58,

    D24_UNORM = 59,

    D32_FLOAT = 60,

    D24_UNORM_S8_UINT = 61,

    D32_FLOAT_S8_UINT = 62,

    ASTC_4x4_UNORM = 63,

    ASTC_5x4_UNORM = 64,

    ASTC_5x5_UNORM = 65,

    ASTC_6x5_UNORM = 66,

    ASTC_6x6_UNORM = 67,

    ASTC_8x5_UNORM = 68,

    ASTC_8x6_UNORM = 69,

    ASTC_8x8_UNORM = 70,

    ASTC_10x5_UNORM = 71,

    ASTC_10x6_UNORM = 72,

    ASTC_10x8_UNORM = 73,

    ASTC_10x10_UNORM = 74,

    ASTC_12x10_UNORM = 75,

    ASTC_12x12_UNORM = 76,

    ASTC_4x4_UNORM_SRGB = 77,

    ASTC_5x4_UNORM_SRGB = 78,

    ASTC_5x5_UNORM_SRGB = 79,

    ASTC_6x5_UNORM_SRGB = 80,

    ASTC_6x6_UNORM_SRGB = 81,

    ASTC_8x5_UNORM_SRGB = 82,

    ASTC_8x6_UNORM_SRGB = 83,

    ASTC_8x8_UNORM_SRGB = 84,

    ASTC_10x5_UNORM_SRGB = 85,

    ASTC_10x6_UNORM_SRGB = 86,

    ASTC_10x8_UNORM_SRGB = 87,

    ASTC_10x10_UNORM_SRGB = 88,

    ASTC_12x10_UNORM_SRGB = 89,

    ASTC_12x12_UNORM_SRGB = 90,

    ASTC_4x4_FLOAT = 91,

    ASTC_5x4_FLOAT = 92,

    ASTC_5x5_FLOAT = 93,

    ASTC_6x5_FLOAT = 94,

    ASTC_6x6_FLOAT = 95,

    ASTC_8x5_FLOAT = 96,

    ASTC_8x6_FLOAT = 97,

    ASTC_8x8_FLOAT = 98,

    ASTC_10x5_FLOAT = 99,

    ASTC_10x6_FLOAT = 100,

    ASTC_10x8_FLOAT = 101,

    ASTC_10x10_FLOAT = 102,

    ASTC_12x10_FLOAT = 103,

    ASTC_12x12_FLOAT = 104
}
