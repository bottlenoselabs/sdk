// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     The colors of the outpost's user interface.
/// </summary>
internal static class Colors
{
    public static readonly Rgba32F Cyan = new(0.45f, 0.9f, 1, 1);
    public static readonly Rgba32F Amber = new(1, 0.72f, 0.2f, 1);
    public static readonly Rgba32F Red = new(0.95f, 0.25f, 0.2f, 1);
    public static readonly Rgba32F Green = new(0.4f, 1, 0.5f, 1);
    public static readonly Rgba32F Blue = new(0.35f, 0.55f, 1, 1);
    public static readonly Rgba32F Violet = new(0.75f, 0.5f, 1, 1);
    public static readonly Rgba32F Dim = new(0.45f, 0.9f, 1, 0.45f);
    public static readonly Rgba32F Transparent = new(0, 0, 0, 0);

    public static Rgba32F WithAlpha(Rgba32F color, float alpha)
    {
        return new Rgba32F(color.R, color.G, color.B, alpha);
    }
}

/// <summary>
///     How each part of the user interface looks. Each is made once, and set before the panels that have it, so frames make no garbage.
/// </summary>
internal static class Styles
{
    // A hologram: light that glows, with corners cut off
    public static readonly UIStyle Hologram = new()
    {
        TextSize = 22,
        TextColor = Colors.Cyan,
        Spacing = 10,
        Padding = 24,
        Panel = new UIBoxStyle(new Rgba32F(0.02f, 0.09f, 0.12f, 0.8f))
        {
            BorderColor = Colors.WithAlpha(Colors.Cyan, 0.8f),
            BorderWidth = 2,
            CornerCut = 32,
            Glow = 18
        },
        Box = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.05f))
        {
            BorderColor = Colors.WithAlpha(Colors.Cyan, 0.3f),
            BorderWidth = 1,
            CornerCut = 12
        },
        Button = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.07f))
        {
            BorderColor = Colors.WithAlpha(Colors.Cyan, 0.3f),
            BorderWidth = 1,
            CornerCut = 10
        },
        SelectedButton = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.18f))
        {
            BorderColor = Colors.WithAlpha(Colors.Cyan, 0.7f),
            BorderWidth = 2,
            CornerCut = 10
        },
        FocusedButton = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.3f))
        {
            BorderColor = Colors.Cyan,
            BorderWidth = 2,
            CornerCut = 10,
            Glow = 10
        },
        PressedButton = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.55f))
        {
            BorderColor = Colors.Cyan,
            BorderWidth = 2,
            CornerCut = 10,
            Glow = 14
        },
        Bar = new UIBoxStyle(Colors.WithAlpha(Colors.Cyan, 0.12f)),
        BarFill = new UIBoxStyle(Colors.Cyan)
    };

    // The skill tree's skills are round, and hide the lines between them
    public static readonly UIStyle SkillTree = Hologram with
    {
        Button = Hologram.Button with { Fill = new Rgba32F(0.04f, 0.14f, 0.18f, 1), CornerCut = 0, CornerRadius = 1000 },
        SelectedButton = Hologram.SelectedButton with { Fill = new Rgba32F(0.07f, 0.24f, 0.3f, 1), CornerCut = 0, CornerRadius = 1000 },
        FocusedButton = Hologram.FocusedButton with { Fill = new Rgba32F(0.1f, 0.32f, 0.4f, 1), CornerCut = 0, CornerRadius = 1000 },
        PressedButton = Hologram.PressedButton with { Fill = new Rgba32F(0.2f, 0.5f, 0.6f, 1), CornerCut = 0, CornerRadius = 1000 }
    };

    // A green screen in the world, as old terminals had
    public static readonly UIStyle Terminal = new()
    {
        TextSize = 26,
        TextColor = Colors.Green,
        Spacing = 12,
        Padding = 28,
        Panel = new UIBoxStyle(new Rgba32F(0.02f, 0.09f, 0.04f, 1))
        {
            BorderColor = Colors.WithAlpha(Colors.Green, 0.5f),
            BorderWidth = 4,
            CornerRadius = 24
        },
        Box = new UIBoxStyle(Colors.Transparent)
        {
            BorderColor = Colors.WithAlpha(Colors.Green, 0.3f),
            BorderWidth = 2,
            CornerRadius = 6
        },
        Button = new UIBoxStyle(Colors.WithAlpha(Colors.Green, 0.12f))
        {
            BorderColor = Colors.WithAlpha(Colors.Green, 0.6f),
            BorderWidth = 2,
            CornerRadius = 6
        },
        FocusedButton = new UIBoxStyle(Colors.WithAlpha(Colors.Green, 0.3f))
        {
            BorderColor = Colors.Green,
            BorderWidth = 3,
            CornerRadius = 6,
            Glow = 8
        },
        PressedButton = new UIBoxStyle(Colors.WithAlpha(Colors.Green, 0.6f))
        {
            BorderColor = Colors.Green,
            BorderWidth = 3,
            CornerRadius = 6,
            Glow = 8
        },
        Bar = new UIBoxStyle(Colors.WithAlpha(Colors.Green, 0.15f)) { CornerRadius = 4 },
        BarFill = new UIBoxStyle(Colors.Green) { CornerRadius = 4 }
    };

    // On the screen, over the world: dark behind the text, to read it over anything
    public static readonly UIStyle Hud = new()
    {
        TextSize = 22,
        TextColor = Rgba32F.White,
        Spacing = 10,
        Padding = 14,
        Panel = new UIBoxStyle(new Rgba32F(0, 0, 0, 0.45f)) { CornerRadius = 10 },
        Bar = new UIBoxStyle(new Rgba32F(1, 1, 1, 0.15f)) { CornerRadius = 4 },
        BarFill = new UIBoxStyle(Colors.Red) { CornerRadius = 4 }
    };

    // Markers at places in the world
    public static readonly UIStyle Marker = new()
    {
        TextSize = 20,
        TextColor = Colors.Amber,
        Spacing = 6,
        Padding = 0,
        Panel = new UIBoxStyle(Colors.Transparent)
    };

    // A diamond: a square with its corners cut off half way
    public static readonly UIBoxStyle Diamond = new(Colors.WithAlpha(Colors.Amber, 0.25f))
    {
        BorderColor = Colors.Amber,
        BorderWidth = 3,
        CornerCut = 16,
        Glow = 10
    };

    public static readonly UIBoxStyle Ring = new(Colors.Transparent)
    {
        BorderColor = Colors.Amber,
        BorderWidth = 8,
        CornerRadius = 1000,
        Glow = 24
    };

    public static readonly UIBoxStyle ThinRing = new(Colors.WithAlpha(Colors.Amber, 0.08f))
    {
        BorderColor = Colors.WithAlpha(Colors.Amber, 0.6f),
        BorderWidth = 3,
        CornerRadius = 1000
    };

    public static readonly UIBoxStyle Separator = new(Colors.WithAlpha(Colors.Cyan, 0.4f));

    public static readonly UIBoxStyle Label = new(new Rgba32F(0.1f, 0.07f, 0.02f, 0.7f))
    {
        BorderColor = Colors.WithAlpha(Colors.Amber, 0.7f),
        BorderWidth = 2,
        CornerRadius = 8
    };
}
