// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

[PublicAPI]
public readonly record struct UIBoxStyle(Rgba32F Fill)
{
    public Rgba32F BorderColor { get; init; }

    public float BorderWidth { get; init; }

    public float CornerRadius { get; init; }

    public float CornerCut { get; init; }

    public float Glow { get; init; }

    public float InnerGlow { get; init; }

    public Rgba32F InnerGlowColor { get; init; }
}
