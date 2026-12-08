// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Decompresses textures on the CPU, for GPUs that can't read their compressed formats, such as many phones'. They then get the
///     uncompressed format with the same channels: four times as many bytes for BC7, and twice as many for BC4 and BC5.
/// </summary>
/// <remarks>
///     <para>
///         From the formats' specification: "BC4", "BC5" and "BC7" in Direct3D's documentation, which are "RGTC" and "BPTC" in Khronos' Data
///         Format Specification. A block's bits are numbered from the lowest of its first byte.
///     </para>
/// </remarks>
internal static class TextureDecoder
{
    private const int BlockPixelCount = TextureFile.BlockSize * TextureFile.BlockSize;

    // BC7's 8 modes, from mode 0
    private static readonly Bc7Mode[] Bc7Modes =
    [
        new(SubsetCount: 3, PartitionBits: 4, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 4, AlphaBits: 0, PBits: Bc7PBits.EachEndpoint, IndexBits: 3, SecondIndexBits: 0),
        new(SubsetCount: 2, PartitionBits: 6, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 6, AlphaBits: 0, PBits: Bc7PBits.EachSubset, IndexBits: 3, SecondIndexBits: 0),
        new(SubsetCount: 3, PartitionBits: 6, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 5, AlphaBits: 0, PBits: Bc7PBits.None, IndexBits: 2, SecondIndexBits: 0),
        new(SubsetCount: 2, PartitionBits: 6, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 7, AlphaBits: 0, PBits: Bc7PBits.EachEndpoint, IndexBits: 2, SecondIndexBits: 0),
        new(SubsetCount: 1, PartitionBits: 0, RotationBits: 2, IndexSelectionBits: 1, ColorBits: 5, AlphaBits: 6, PBits: Bc7PBits.None, IndexBits: 2, SecondIndexBits: 3),
        new(SubsetCount: 1, PartitionBits: 0, RotationBits: 2, IndexSelectionBits: 0, ColorBits: 7, AlphaBits: 8, PBits: Bc7PBits.None, IndexBits: 2, SecondIndexBits: 2),
        new(SubsetCount: 1, PartitionBits: 0, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 7, AlphaBits: 7, PBits: Bc7PBits.EachEndpoint, IndexBits: 4, SecondIndexBits: 0),
        new(SubsetCount: 2, PartitionBits: 6, RotationBits: 0, IndexSelectionBits: 0, ColorBits: 5, AlphaBits: 5, PBits: Bc7PBits.EachEndpoint, IndexBits: 2, SecondIndexBits: 0)
    ];

    private enum Bc7PBits
    {
        None,

        // A P-bit for each endpoint, as the lowest bit of each of its channels
        EachEndpoint,

        // A P-bit for each subset, shared by its two endpoints
        EachSubset
    }

    // How far from the first endpoint to the second each index is, in 64ths, by the number of bits of the index
    private static ReadOnlySpan<byte> Bc7Weights2 => [0, 21, 43, 64];

    private static ReadOnlySpan<byte> Bc7Weights3 => [0, 9, 18, 27, 37, 46, 55, 64];

    private static ReadOnlySpan<byte> Bc7Weights4 => [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    // The subset of each pixel, from the top left, for each of the 64 partitions of the modes with 2 subsets
    private static ReadOnlySpan<byte> Bc7Partitions2 =>
    [
        0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1,
        0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
        0, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 1,
        0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 1,
        0, 0, 1, 1, 0, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 0, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1,
        0, 0, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1,
        0, 0, 0, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1,
        0, 0, 0, 0, 1, 0, 0, 0, 1, 1, 1, 0, 1, 1, 1, 1,
        0, 1, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 1, 1, 0,
        0, 1, 1, 1, 0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0,
        0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 1, 0, 0, 0, 1, 1, 0, 0, 1, 1, 1, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 1, 0, 0,
        0, 1, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 0, 1,
        0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0,
        0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 1, 0, 0,
        0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0,
        0, 0, 1, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1, 1, 0, 0,
        0, 0, 0, 1, 0, 1, 1, 1, 1, 1, 1, 0, 1, 0, 0, 0,
        0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0,
        0, 1, 1, 1, 0, 0, 0, 1, 1, 0, 0, 0, 1, 1, 1, 0,
        0, 0, 1, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 1, 0, 0,
        0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1,
        0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 1, 1, 1, 1,
        0, 1, 0, 1, 1, 0, 1, 0, 0, 1, 0, 1, 1, 0, 1, 0,
        0, 0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 1, 0, 0,
        0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0,
        0, 1, 0, 1, 0, 1, 0, 1, 1, 0, 1, 0, 1, 0, 1, 0,
        0, 1, 1, 0, 1, 0, 0, 1, 0, 1, 1, 0, 1, 0, 0, 1,
        0, 1, 0, 1, 1, 0, 1, 0, 1, 0, 1, 0, 0, 1, 0, 1,
        0, 1, 1, 1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 1, 1, 0,
        0, 0, 0, 1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 0, 0, 0,
        0, 0, 1, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 1, 0, 0,
        0, 0, 1, 1, 1, 0, 1, 1, 1, 1, 0, 1, 1, 1, 0, 0,
        0, 1, 1, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 1, 1, 0,
        0, 0, 1, 1, 1, 1, 0, 0, 1, 1, 0, 0, 0, 0, 1, 1,
        0, 1, 1, 0, 0, 1, 1, 0, 1, 0, 0, 1, 1, 0, 0, 1,
        0, 0, 0, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 0, 0, 0,
        0, 1, 0, 0, 1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0,
        0, 0, 1, 0, 0, 1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 1, 0, 0, 1, 0,
        0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 1, 0, 0, 1, 0, 0,
        0, 1, 1, 0, 1, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 1,
        0, 0, 1, 1, 0, 1, 1, 0, 1, 1, 0, 0, 1, 0, 0, 1,
        0, 1, 1, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1, 1, 0, 0,
        0, 0, 1, 1, 1, 0, 0, 1, 1, 1, 0, 0, 0, 1, 1, 0,
        0, 1, 1, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 1,
        0, 1, 1, 0, 0, 0, 1, 1, 0, 0, 1, 1, 1, 0, 0, 1,
        0, 1, 1, 1, 1, 1, 1, 0, 1, 0, 0, 0, 0, 0, 0, 1,
        0, 0, 0, 1, 1, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1, 1,
        0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1,
        0, 0, 1, 1, 0, 0, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0,
        0, 0, 1, 0, 0, 0, 1, 0, 1, 1, 1, 0, 1, 1, 1, 0,
        0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 1, 1, 0, 1, 1, 1
    ];

    // The same for the modes with 3 subsets
    private static ReadOnlySpan<byte> Bc7Partitions3 =>
    [
        0, 0, 1, 1, 0, 0, 1, 1, 0, 2, 2, 1, 2, 2, 2, 2,
        0, 0, 0, 1, 0, 0, 1, 1, 2, 2, 1, 1, 2, 2, 2, 1,
        0, 0, 0, 0, 2, 0, 0, 1, 2, 2, 1, 1, 2, 2, 1, 1,
        0, 2, 2, 2, 0, 0, 2, 2, 0, 0, 1, 1, 0, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 1, 1, 2, 2,
        0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 2, 2, 0, 0, 2, 2,
        0, 0, 2, 2, 0, 0, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 1, 1, 0, 0, 1, 1, 2, 2, 1, 1, 2, 2, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
        0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2,
        0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2,
        0, 0, 1, 2, 0, 0, 1, 2, 0, 0, 1, 2, 0, 0, 1, 2,
        0, 1, 1, 2, 0, 1, 1, 2, 0, 1, 1, 2, 0, 1, 1, 2,
        0, 1, 2, 2, 0, 1, 2, 2, 0, 1, 2, 2, 0, 1, 2, 2,
        0, 0, 1, 1, 0, 1, 1, 2, 1, 1, 2, 2, 1, 2, 2, 2,
        0, 0, 1, 1, 2, 0, 0, 1, 2, 2, 0, 0, 2, 2, 2, 0,
        0, 0, 0, 1, 0, 0, 1, 1, 0, 1, 1, 2, 1, 1, 2, 2,
        0, 1, 1, 1, 0, 0, 1, 1, 2, 0, 0, 1, 2, 2, 0, 0,
        0, 0, 0, 0, 1, 1, 2, 2, 1, 1, 2, 2, 1, 1, 2, 2,
        0, 0, 2, 2, 0, 0, 2, 2, 0, 0, 2, 2, 1, 1, 1, 1,
        0, 1, 1, 1, 0, 1, 1, 1, 0, 2, 2, 2, 0, 2, 2, 2,
        0, 0, 0, 1, 0, 0, 0, 1, 2, 2, 2, 1, 2, 2, 2, 1,
        0, 0, 0, 0, 0, 0, 1, 1, 0, 1, 2, 2, 0, 1, 2, 2,
        0, 0, 0, 0, 1, 1, 0, 0, 2, 2, 1, 0, 2, 2, 1, 0,
        0, 1, 2, 2, 0, 1, 2, 2, 0, 0, 1, 1, 0, 0, 0, 0,
        0, 0, 1, 2, 0, 0, 1, 2, 1, 1, 2, 2, 2, 2, 2, 2,
        0, 1, 1, 0, 1, 2, 2, 1, 1, 2, 2, 1, 0, 1, 1, 0,
        0, 0, 0, 0, 0, 1, 1, 0, 1, 2, 2, 1, 1, 2, 2, 1,
        0, 0, 2, 2, 1, 1, 0, 2, 1, 1, 0, 2, 0, 0, 2, 2,
        0, 1, 1, 0, 0, 1, 1, 0, 2, 0, 0, 2, 2, 2, 2, 2,
        0, 0, 1, 1, 0, 1, 2, 2, 0, 1, 2, 2, 0, 0, 1, 1,
        0, 0, 0, 0, 2, 0, 0, 0, 2, 2, 1, 1, 2, 2, 2, 1,
        0, 0, 0, 0, 0, 0, 0, 2, 1, 1, 2, 2, 1, 2, 2, 2,
        0, 2, 2, 2, 0, 0, 2, 2, 0, 0, 1, 2, 0, 0, 1, 1,
        0, 0, 1, 1, 0, 0, 1, 2, 0, 0, 2, 2, 0, 2, 2, 2,
        0, 1, 2, 0, 0, 1, 2, 0, 0, 1, 2, 0, 0, 1, 2, 0,
        0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 0, 0, 0, 0,
        0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2, 0,
        0, 1, 2, 0, 2, 0, 1, 2, 1, 2, 0, 1, 0, 1, 2, 0,
        0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 0, 0, 1, 1,
        0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 0, 0, 0, 0, 1, 1,
        0, 1, 0, 1, 0, 1, 0, 1, 2, 2, 2, 2, 2, 2, 2, 2,
        0, 0, 0, 0, 0, 0, 0, 0, 2, 1, 2, 1, 2, 1, 2, 1,
        0, 0, 2, 2, 1, 1, 2, 2, 0, 0, 2, 2, 1, 1, 2, 2,
        0, 0, 2, 2, 0, 0, 1, 1, 0, 0, 2, 2, 0, 0, 1, 1,
        0, 2, 2, 0, 1, 2, 2, 1, 0, 2, 2, 0, 1, 2, 2, 1,
        0, 1, 0, 1, 2, 2, 2, 2, 2, 2, 2, 2, 0, 1, 0, 1,
        0, 0, 0, 0, 2, 1, 2, 1, 2, 1, 2, 1, 2, 1, 2, 1,
        0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 2, 2, 2, 2,
        0, 2, 2, 2, 0, 1, 1, 1, 0, 2, 2, 2, 0, 1, 1, 1,
        0, 0, 0, 2, 1, 1, 1, 2, 0, 0, 0, 2, 1, 1, 1, 2,
        0, 0, 0, 0, 2, 1, 1, 2, 2, 1, 1, 2, 2, 1, 1, 2,
        0, 2, 2, 2, 0, 1, 1, 1, 0, 1, 1, 1, 0, 2, 2, 2,
        0, 0, 0, 2, 1, 1, 1, 2, 1, 1, 1, 2, 0, 0, 0, 2,
        0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 2, 2, 2, 2,
        0, 0, 0, 0, 0, 0, 0, 0, 2, 1, 1, 2, 2, 1, 1, 2,
        0, 1, 1, 0, 0, 1, 1, 0, 2, 2, 2, 2, 2, 2, 2, 2,
        0, 0, 2, 2, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 2, 2,
        0, 0, 2, 2, 1, 1, 2, 2, 1, 1, 2, 2, 0, 0, 2, 2,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 1, 1, 2,
        0, 0, 0, 2, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0, 1,
        0, 2, 2, 2, 1, 2, 2, 2, 0, 2, 2, 2, 1, 2, 2, 2,
        0, 1, 0, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2,
        0, 1, 1, 1, 2, 0, 1, 1, 2, 2, 0, 1, 2, 2, 2, 0
    ];

    // The anchor pixel of the second subset, for each partition of the modes with 2 subsets: its index has one bit less, the highest,
    // which is 0. The first subset's is always the first pixel
    private static ReadOnlySpan<byte> Bc7Anchors2 =>
    [
        15, 15, 15, 15, 15, 15, 15, 15,
        15, 15, 15, 15, 15, 15, 15, 15,
        15, 2, 8, 2, 2, 8, 8, 15,
        2, 8, 2, 2, 8, 8, 2, 2,
        15, 15, 6, 8, 2, 8, 15, 15,
        2, 8, 2, 2, 2, 15, 15, 6,
        6, 2, 6, 8, 15, 15, 2, 2,
        15, 15, 15, 15, 15, 2, 2, 15
    ];

    // The anchor pixels of the second and third subsets, for each partition of the modes with 3 subsets
    private static ReadOnlySpan<byte> Bc7Anchors3Second =>
    [
        3, 3, 15, 15, 8, 3, 15, 15,
        8, 8, 6, 6, 6, 5, 3, 3,
        3, 3, 8, 15, 3, 3, 6, 10,
        5, 8, 8, 6, 8, 5, 15, 15,
        8, 15, 3, 5, 6, 10, 8, 15,
        15, 3, 15, 5, 15, 15, 15, 15,
        3, 15, 5, 5, 5, 8, 5, 10,
        5, 10, 8, 13, 15, 12, 3, 3
    ];

    private static ReadOnlySpan<byte> Bc7Anchors3Third =>
    [
        15, 8, 8, 3, 15, 15, 3, 8,
        15, 15, 15, 15, 15, 15, 15, 8,
        15, 8, 15, 3, 15, 8, 15, 8,
        3, 15, 6, 10, 15, 15, 10, 8,
        15, 3, 15, 10, 10, 8, 9, 10,
        6, 15, 8, 15, 3, 6, 6, 8,
        15, 3, 15, 15, 15, 15, 15, 15,
        15, 15, 15, 15, 3, 15, 15, 8
    ];

    /// <summary>
    ///     Gets the uncompressed format that a format is decompressed to, with the same channels; or the same format, when it isn't
    ///     compressed.
    /// </summary>
    public static TextureFileFormat GetDecompressedFormat(TextureFileFormat format)
    {
        return format switch
        {
            TextureFileFormat.Bc4 => TextureFileFormat.R8,
            TextureFileFormat.Bc5 => TextureFileFormat.Rg8,
            TextureFileFormat.Bc7 => TextureFileFormat.Rgba8,
            TextureFileFormat.Bc7Srgb => TextureFileFormat.Rgba8Srgb,
            _ => format
        };
    }

    /// <summary>
    ///     Decompresses a level of a texture.
    /// </summary>
    /// <param name="format">The level's compressed format.</param>
    /// <param name="width">The level's width in pixels.</param>
    /// <param name="height">The level's height in pixels.</param>
    /// <param name="blocks">The level's blocks.</param>
    /// <param name="pixels">Where to write its pixels, in <see cref="GetDecompressedFormat" />, rows from the top.</param>
    public static void Decompress(
        TextureFileFormat format,
        int width,
        int height,
        ReadOnlySpan<byte> blocks,
        Span<byte> pixels)
    {
        var decompressedFormat = GetDecompressedFormat(format);
        var blockLength = TextureFile.GetLevelLength(format, TextureFile.BlockSize, TextureFile.BlockSize);
        var channelCount = TextureFile.GetLevelLength(decompressedFormat, 1, 1);
        var blockColumnCount = (width + TextureFile.BlockSize - 1) / TextureFile.BlockSize;
        var blockRowCount = (height + TextureFile.BlockSize - 1) / TextureFile.BlockSize;
        Span<byte> blockPixels = stackalloc byte[BlockPixelCount * 4];
        for (var blockRow = 0; blockRow < blockRowCount; blockRow++)
        {
            for (var blockColumn = 0; blockColumn < blockColumnCount; blockColumn++)
            {
                var block = blocks.Slice(((blockRow * blockColumnCount) + blockColumn) * blockLength, blockLength);
                DecompressBlock(format, block, blockPixels);
                CopyBlock(blockPixels, channelCount, blockColumn, blockRow, width, height, pixels);
            }
        }
    }

    /// <summary>
    ///     Decompresses one block: 4 by 4 pixels, from the top left, with red, green, blue and alpha. BC4 has only red, and BC5 red and
    ///     green: the others are 0, and alpha 255.
    /// </summary>
    public static void DecompressBlock(
        TextureFileFormat format,
        ReadOnlySpan<byte> block,
        Span<byte> pixels)
    {
        switch (format)
        {
            case TextureFileFormat.Bc4:
                pixels.Clear();
                DecompressBc4(block, pixels);
                SetAlpha(pixels);
                break;
            case TextureFileFormat.Bc5:
                pixels.Clear();
                DecompressBc4(block[..8], pixels);
                DecompressBc4(block[8..], pixels[1..]);
                SetAlpha(pixels);
                break;
            case TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb:
                DecompressBc7(block, pixels);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, "It isn't a compressed format.");
        }
    }

    // The pixels of the block that are in the level: blocks at the right and bottom edges can go past it
    private static void CopyBlock(
        ReadOnlySpan<byte> blockPixels,
        int channelCount,
        int blockColumn,
        int blockRow,
        int width,
        int height,
        Span<byte> pixels)
    {
        var left = blockColumn * TextureFile.BlockSize;
        var top = blockRow * TextureFile.BlockSize;
        var columnCount = Math.Min(TextureFile.BlockSize, width - left);
        var rowCount = Math.Min(TextureFile.BlockSize, height - top);
        for (var y = 0; y < rowCount; y++)
        {
            for (var x = 0; x < columnCount; x++)
            {
                var source = blockPixels.Slice(((y * TextureFile.BlockSize) + x) * 4, channelCount);
                source.CopyTo(pixels[((((top + y) * width) + left + x) * channelCount)..]);
            }
        }
    }

    private static void SetAlpha(Span<byte> pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = 255;
        }
    }

    // BC4: the two endpoints, a byte each, and an index of 3 bits for each pixel. Into the first channel of each pixel, which has 4
    private static void DecompressBc4(ReadOnlySpan<byte> block, Span<byte> pixels)
    {
        Span<byte> values = stackalloc byte[8];
        int first = block[0];
        int second = block[1];
        values[0] = (byte)first;
        values[1] = (byte)second;
        if (first > second)
        {
            // 6 values between them, in sevenths, rounded
            for (var i = 1; i <= 6; i++)
            {
                values[i + 1] = (byte)((((7 - i) * first) + (i * second) + 3) / 7);
            }
        }
        else
        {
            // 4 values between them, in fifths, then black and white
            for (var i = 1; i <= 4; i++)
            {
                values[i + 1] = (byte)((((5 - i) * first) + (i * second) + 2) / 5);
            }

            values[6] = 0;
            values[7] = 255;
        }

        // 48 bits of indices, from the third byte
        var indices = BinaryPrimitives.ReadUInt64LittleEndian(block) >> 16;
        for (var i = 0; i < BlockPixelCount; i++)
        {
            pixels[i * 4] = values[(int)((indices >> (i * 3)) & 7)];
        }
    }

    private static void DecompressBc7(ReadOnlySpan<byte> block, Span<byte> pixels)
    {
        var bits = new BitReader(BinaryPrimitives.ReadUInt128LittleEndian(block));

        // The mode is the number of 0 bits before the first 1
        var modeNumber = 0;
        while (modeNumber < Bc7Modes.Length && bits.Read(1) == 0)
        {
            modeNumber++;
        }

        // A block without a mode is reserved: transparent black
        if (modeNumber == Bc7Modes.Length)
        {
            pixels.Clear();
            return;
        }

        var mode = Bc7Modes[modeNumber];
        var partition = bits.Read(mode.PartitionBits);
        var rotation = bits.Read(mode.RotationBits);
        var indexSelection = bits.Read(mode.IndexSelectionBits);

        // Two endpoints for each subset, each with red, green, blue and alpha: all reds first, then all greens, blues and alphas
        var endpointCount = mode.SubsetCount * 2;
        Span<int> endpoints = stackalloc int[endpointCount * 4];
        for (var channel = 0; channel < 4; channel++)
        {
            var channelBits = channel < 3 ? mode.ColorBits : mode.AlphaBits;
            for (var endpoint = 0; endpoint < endpointCount; endpoint++)
            {
                endpoints[(endpoint * 4) + channel] = bits.Read(channelBits);
            }
        }

        ReadPBits(ref bits, mode, endpoints);
        ExpandEndpoints(mode, endpoints);

        // The indices of the pixels, then the second ones in modes 4 and 5
        Span<int> indices = stackalloc int[BlockPixelCount];
        Span<int> secondIndices = stackalloc int[BlockPixelCount];
        for (var i = 0; i < BlockPixelCount; i++)
        {
            var isAnchor = i == GetAnchor(mode.SubsetCount, partition, GetSubset(mode.SubsetCount, partition, i));
            indices[i] = bits.Read(isAnchor ? mode.IndexBits - 1 : mode.IndexBits);
        }

        for (var i = 0; i < BlockPixelCount && mode.SecondIndexBits > 0; i++)
        {
            secondIndices[i] = bits.Read(i == 0 ? mode.SecondIndexBits - 1 : mode.SecondIndexBits);
        }

        for (var i = 0; i < BlockPixelCount; i++)
        {
            var endpoint = GetSubset(mode.SubsetCount, partition, i) * 2;
            var first = endpoints.Slice(endpoint * 4, 4);
            var second = endpoints.Slice((endpoint + 1) * 4, 4);
            var pixel = pixels.Slice(i * 4, 4);
            if (mode.SecondIndexBits == 0)
            {
                var weight = GetWeight(mode.IndexBits, indices[i]);
                for (var channel = 0; channel < 4; channel++)
                {
                    pixel[channel] = Interpolate(first[channel], second[channel], weight);
                }
            }
            else
            {
                // Mode 4 with the index selection bit: colors use the second indices, and alpha the first
                var isSwapped = indexSelection == 1;
                var colorWeight = isSwapped ? GetWeight(mode.SecondIndexBits, secondIndices[i]) : GetWeight(mode.IndexBits, indices[i]);
                var alphaWeight = isSwapped ? GetWeight(mode.IndexBits, indices[i]) : GetWeight(mode.SecondIndexBits, secondIndices[i]);
                for (var channel = 0; channel < 3; channel++)
                {
                    pixel[channel] = Interpolate(first[channel], second[channel], colorWeight);
                }

                pixel[3] = Interpolate(first[3], second[3], alphaWeight);
            }

            // Modes 4 and 5 can have stored alpha in another channel, and that channel in alpha
            if (rotation > 0)
            {
                (pixel[rotation - 1], pixel[3]) = (pixel[3], pixel[rotation - 1]);
            }
        }
    }

    // A P-bit is the lowest bit of each channel of the endpoints that have it, below their stored bits
    private static void ReadPBits(
        ref BitReader bits,
        Bc7Mode mode,
        Span<int> endpoints)
    {
        if (mode.PBits == Bc7PBits.None)
        {
            return;
        }

        var endpointCount = mode.SubsetCount * 2;
        var pBit = 0;
        for (var endpoint = 0; endpoint < endpointCount; endpoint++)
        {
            // A subset's shared bit is read with its first endpoint
            if (mode.PBits == Bc7PBits.EachEndpoint || endpoint % 2 == 0)
            {
                pBit = bits.Read(1);
            }

            for (var channel = 0; channel < 4; channel++)
            {
                endpoints[(endpoint * 4) + channel] = (endpoints[(endpoint * 4) + channel] << 1) | pBit;
            }
        }
    }

    // From the endpoints' bits to bytes: their highest bits are repeated in the lowest. Without alpha bits, alpha is 255
    private static void ExpandEndpoints(Bc7Mode mode, Span<int> endpoints)
    {
        var pBitCount = mode.PBits == Bc7PBits.None ? 0 : 1;
        var colorBits = mode.ColorBits + pBitCount;
        var alphaBits = mode.AlphaBits + pBitCount;
        for (var i = 0; i < endpoints.Length; i++)
        {
            var isAlpha = i % 4 == 3;
            if (isAlpha && mode.AlphaBits == 0)
            {
                endpoints[i] = 255;
                continue;
            }

            var bitCount = isAlpha ? alphaBits : colorBits;
            var value = endpoints[i] << (8 - bitCount);
            endpoints[i] = value | (value >> bitCount);
        }
    }

    private static int GetSubset(
        int subsetCount,
        int partition,
        int pixel)
    {
        return subsetCount switch
        {
            2 => Bc7Partitions2[(partition * BlockPixelCount) + pixel],
            3 => Bc7Partitions3[(partition * BlockPixelCount) + pixel],
            _ => 0
        };
    }

    private static int GetAnchor(
        int subsetCount,
        int partition,
        int subset)
    {
        return subset switch
        {
            0 => 0,
            1 => subsetCount == 2 ? Bc7Anchors2[partition] : Bc7Anchors3Second[partition],
            _ => Bc7Anchors3Third[partition]
        };
    }

    private static int GetWeight(int indexBits, int index)
    {
        return indexBits switch
        {
            2 => Bc7Weights2[index],
            3 => Bc7Weights3[index],
            _ => Bc7Weights4[index]
        };
    }

    private static byte Interpolate(
        int first,
        int second,
        int weight)
    {
        return (byte)((((64 - weight) * first) + (weight * second) + 32) >> 6);
    }

    // The bits of a block, from the lowest
    private struct BitReader(UInt128 bits)
    {
        private UInt128 _bits = bits;

        public int Read(int count)
        {
            var value = (int)(ulong)(_bits & ((UInt128.One << count) - 1));
            _bits >>= count;
            return value;
        }
    }

    // A mode of BC7: its number of subsets, and the number of bits of each part of the block
    private sealed record Bc7Mode(
        int SubsetCount,
        int PartitionBits,
        int RotationBits,
        int IndexSelectionBits,
        int ColorBits,
        int AlphaBits,
        Bc7PBits PBits,
        int IndexBits,
        int SecondIndexBits);
}
