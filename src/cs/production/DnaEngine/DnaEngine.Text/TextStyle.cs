// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.Text;

[PublicAPI]
public readonly record struct TextStyle(Rgba32F Color)
{
    public Rgba32F OutlineColor { get; init; }

    public float OutlineWidth { get; init; }

    public Rgba32F ShadowColor { get; init; }

    public Vector2 ShadowOffset { get; init; }

    public float ShadowSoftness { get; init; }
}
