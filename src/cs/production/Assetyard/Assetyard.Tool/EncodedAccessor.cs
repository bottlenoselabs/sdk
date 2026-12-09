// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal sealed class EncodedAccessor
{
    public required int ComponentType { get; init; }

    public required string Type { get; init; }

    public bool IsNormalized { get; init; }

    public required int Count { get; init; }

    public required int Stride { get; init; }

    public byte[]? Compressed { get; init; }

    public byte[]? Elements { get; init; }

    public string Mode { get; init; } = MeshEncoding.AttributesMode;

    public string Filter { get; init; } = MeshEncoding.NoFilter;

    public int? Target { get; init; }

    public bool KeepsBounds { get; init; }

    public float[]? Minimum { get; init; }

    public float[]? Maximum { get; init; }
}
