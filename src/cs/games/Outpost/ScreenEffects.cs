// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     Meta: how the player feels, shown on the screen, but not part of the world. The screen's edges flash red when they're hurt, and
///     pulse red while their health is low. They're under the HUD, so the health it shows is always readable, and a setting turns them
///     off for players who find them hard to look at.
/// </summary>
internal static class ScreenEffects
{
    public const int Panel = 5;

    private static readonly TimeSpan FlashTime = TimeSpan.FromSeconds(0.6);
    private static readonly Rgba32F Hurt = new(0.75f, 0, 0, 0.9f);

    public static void Describe(
        GameUI ui,
        Station station,
        Settings settings,
        Vector2 screenSize)
    {
        if (!settings.AreScreenEffectsOn)
        {
            return;
        }

        // A flash that fades, and a slow pulse, about once a second
        var flash = 1 - Math.Clamp((float)(station.SinceHurt / FlashTime), 0, 1);
        var pulse = 0.5f + (0.5f * MathF.Sin((float)station.Time.TotalSeconds * 6));
        var lowHealth = station.IsHealthLow ? 0.55f + (0.25f * pulse) : 0;
        var strength = Math.Max(flash, lowHealth);
        if (strength <= 0)
        {
            return;
        }

        // A box over the whole screen, transparent but for a red glow in from its edges: a vignette. The mouse goes through it
        var vignette = new UIBoxStyle(Colors.Transparent) { InnerGlow = screenSize.Y * 0.3f, InnerGlowColor = Hurt };
        var placement = UIPlacement.OnScreen(Vector2.Zero, screenSize) with { IsMouseTransparent = true };
        ui.BeginPanel(Panel, placement, screenSize, vignette, strength);
        ui.EndPanel();
    }
}
