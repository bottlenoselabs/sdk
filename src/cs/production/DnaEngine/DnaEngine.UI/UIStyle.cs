// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     How a <see cref="GameUI" /> looks: its text, spacing, panels and buttons. Sizes are in the panels' units.
/// </summary>
[PublicAPI]
public sealed record UIStyle
{
    /// <summary>
    ///     Gets the size of text: how many units an em is.
    /// </summary>
    public float TextSize { get; init; } = 24;

    /// <summary>
    ///     Gets the color of text.
    /// </summary>
    public Rgba32F TextColor { get; init; } = Rgba32F.White;

    /// <summary>
    ///     Gets the space between what's next to each other in rows, columns and grids.
    /// </summary>
    public float Spacing { get; init; } = 8;

    /// <summary>
    ///     Gets the space between the edge of a panel, a box or a button and what's in it.
    /// </summary>
    public float Padding { get; init; } = 12;

    /// <summary>
    ///     Gets how panels look.
    /// </summary>
    public UIBoxStyle Panel { get; init; } = new(new Rgba32F(0.05f, 0.08f, 0.1f, 0.85f));

    /// <summary>
    ///     Gets how boxes look, unless they're given a style of their own.
    /// </summary>
    public UIBoxStyle Box { get; init; } = new(new Rgba32F(1, 1, 1, 0.08f));

    /// <summary>
    ///     Gets how buttons look.
    /// </summary>
    public UIBoxStyle Button { get; init; } = new(new Rgba32F(1, 1, 1, 0.12f)) { CornerRadius = 4 };

    /// <summary>
    ///     Gets how the button with the focus looks: the one the keyboard or the gamepad would press, or under the mouse.
    /// </summary>
    public UIBoxStyle FocusedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.25f)) { BorderColor = Rgba32F.White, BorderWidth = 2, CornerRadius = 4 };

    /// <summary>
    ///     Gets how a selected button looks, such as the tab that's open, when it doesn't have the focus.
    /// </summary>
    public UIBoxStyle SelectedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.2f)) { BorderColor = new Rgba32F(1, 1, 1, 0.6f), BorderWidth = 1, CornerRadius = 4 };

    /// <summary>
    ///     Gets how the empty part of a progress bar looks, such as what's left to fill of a health bar.
    /// </summary>
    public UIBoxStyle Bar { get; init; } = new(new Rgba32F(1, 1, 1, 0.1f)) { CornerRadius = 2 };

    /// <summary>
    ///     Gets how the full part of a progress bar looks.
    /// </summary>
    public UIBoxStyle BarFill { get; init; } = new(new Rgba32F(0.3f, 0.8f, 1, 1)) { CornerRadius = 2 };

    /// <summary>
    ///     Gets how a button looks while it's pressed.
    /// </summary>
    public UIBoxStyle PressedButton { get; init; } = new(new Rgba32F(1, 1, 1, 0.4f)) { BorderColor = Rgba32F.White, BorderWidth = 2, CornerRadius = 4 };
}
