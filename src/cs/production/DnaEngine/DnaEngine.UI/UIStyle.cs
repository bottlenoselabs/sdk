// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

[PublicAPI]
public sealed record UIStyle
{
    public float TextSize { get; init; } = 24;

    public Rgba32F TextColor { get; init; } = Rgba32F.White;

    public float Spacing { get; init; } = 8;

    public float Padding { get; init; } = 12;

    public UIBoxStyle Panel { get; init; } = new(new Rgba32F(0.05f, 0.08f, 0.1f, 0.85f));

    public UIBoxStyle Box { get; init; } = new(new Rgba32F(1, 1, 1, 0.08f));

    public UIBoxStyle Button { get; init; } = new(new Rgba32F(1, 1, 1, 0.12f)) { CornerRadius = 4 };

    public UIBoxStyle FocusedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.25f)) { BorderColor = Rgba32F.White, BorderWidth = 2, CornerRadius = 4 };

    public UIBoxStyle SelectedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.2f)) { BorderColor = new Rgba32F(1, 1, 1, 0.6f), BorderWidth = 1, CornerRadius = 4 };

    public UIBoxStyle Bar { get; init; } = new(new Rgba32F(1, 1, 1, 0.1f)) { CornerRadius = 2 };

    public UIBoxStyle BarFill { get; init; } = new(new Rgba32F(0.3f, 0.8f, 1, 1)) { CornerRadius = 2 };

    public UIBoxStyle PressedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.4f)) { BorderColor = Rgba32F.White, BorderWidth = 2, CornerRadius = 4 };
}
