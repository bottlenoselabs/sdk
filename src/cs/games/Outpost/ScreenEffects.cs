// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal sealed class ScreenEffects
{
    public const int Panel = 5;

    private static readonly TimeSpan FlashTime = TimeSpan.FromSeconds(0.6);
    private static readonly Rgba32F Hurt = new(0.75f, 0, 0, 0.9f);

    private TimeSpan _time;
    private int? _health;
    private TimeSpan _sinceHurt = FlashTime;

    public void Describe(
        GameUI ui,
        in Health health,
        Settings settings,
        Vector2 screenSize,
        TimeSpan deltaTime)
    {
        _time += deltaTime;
        _sinceHurt = health.Value < _health ? TimeSpan.Zero : _sinceHurt + deltaTime;
        _health = health.Value;
        if (!settings.AreScreenEffectsOn)
        {
            return;
        }

        var flash = 1 - Math.Clamp((float)(_sinceHurt / FlashTime), 0, 1);
        var pulse = 0.5f + (0.5f * MathF.Sin((float)_time.TotalSeconds * 6));
        var lowHealth = health.IsLow ? 0.55f + (0.25f * pulse) : 0;
        var strength = Math.Max(flash, lowHealth);
        if (strength <= 0)
        {
            return;
        }

        var vignette = new UIBoxStyle(Colors.Transparent) { InnerGlow = screenSize.Y * 0.3f, InnerGlowColor = Hurt };
        var placement = UIPlacement.OnScreen(Vector2.Zero, screenSize) with { IsMouseTransparent = true };
        ui.BeginPanel(Panel, placement, screenSize, vignette, strength);
        ui.EndPanel();
    }
}
