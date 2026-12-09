// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public struct GpuViewport
{
    public float X;

    public float Y;

    public float Width;

    public float Height;

    public float MinDepth;

    public float MaxDepth;
}
