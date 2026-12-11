// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal sealed class Hud
{
    public const int HealthPanel = 1;
    public const int AmmoPanel = 2;
    public const int ObjectivePanel = 3;

    public const float DesignWidth = 1280;
    public const float DesignHeight = 720;
    private const float Margin = 24;

    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.5);

    private string? _objective;
    private TimeSpan _sinceObjectiveChanged;
    private int? _health;
    private TimeSpan _sinceHealthChanged;

    public static UIPlacement Place(
        Vector2 position,
        Vector2 screenSize,
        float scale)
    {
        return UIPlacement.OnScreen(position * scale, screenSize, scale);
    }

    public void Describe(
        GameUI ui,
        in Health health,
        in Ammo ammo,
        in Reactor reactor,
        Settings settings,
        Icons icons,
        Vector2 screenSize,
        TimeSpan deltaTime)
    {
        var scale = screenSize.Y / DesignHeight;
        var width = screenSize.X / scale;
        ui.Style = Styles.Hud;

        var objective = reactor.IsOverheating ? "VENT THE REACTOR AT THE TERMINAL" : "OPEN THE REACTOR'S DOOR";
        _sinceObjectiveChanged = ReferenceEquals(objective, _objective) ? _sinceObjectiveChanged + deltaTime : TimeSpan.Zero;
        _objective = objective;
        _sinceHealthChanged = health.Value == _health ? _sinceHealthChanged + deltaTime : TimeSpan.Zero;
        _health = health.Value;

        var isHealthShown = settings.IsClassicHud || health.IsLow;
        var healthOpacity = isHealthShown ? 1 : FadeOut(_sinceHealthChanged);
        if (healthOpacity > 0)
        {
            var healthSize = new Vector2(340, 72);
            var healthPlacement = Place(new Vector2(Margin, DesignHeight - Margin - healthSize.Y), screenSize, scale);
            ui.BeginPanel(HealthPanel, healthPlacement, healthSize, opacity: healthOpacity);
            ui.BeginRow(14, UIAlignment.Center);
            ui.Image(icons[Icon.Heart], new Vector2(40), Colors.Red);
            ui.BeginColumn(6);
            ui.Text("HEALTH", 16, Colors.WithAlpha(Rgba32F.White, 0.7f));
            ui.ProgressBar(health.Value / (float)Health.Maximum, new Vector2(180, 14));
            ui.EndColumn();
            ui.Text($"{health.Value}", 30);
            ui.EndRow();
            ui.EndPanel();
        }

        if (settings.IsClassicHud)
        {
            var ammoSize = new Vector2(220, 72);
            ui.BeginPanel(AmmoPanel, Place(new Vector2(width - Margin - ammoSize.X, DesignHeight - Margin - ammoSize.Y), screenSize, scale), ammoSize);
            ui.BeginRow(12, UIAlignment.End);
            ui.Image(icons[Icon.Bullet], new Vector2(40), Colors.Amber);
            ui.Text($"{ammo.Loaded}", 34);
            ui.Text($"/ {ammo.Reserve}", 20, Colors.WithAlpha(Rgba32F.White, 0.7f));
            ui.EndRow();
            ui.EndPanel();
        }

        var objectiveOpacity = settings.IsClassicHud ? 1 : FadeOut(_sinceObjectiveChanged);
        if (objectiveOpacity > 0)
        {
            var objectiveSize = new Vector2(470, 84);
            ui.BeginPanel(ObjectivePanel, Place(new Vector2(Margin), screenSize, scale), objectiveSize, opacity: objectiveOpacity);
            ui.Text("OBJECTIVE", 16, Colors.Amber);
            ui.Text(objective, 20);
            ui.EndPanel();
        }
    }

    private static float FadeOut(TimeSpan since)
    {
        var fading = (since - ShownFor) / FadeTime;
        return 1 - Math.Clamp((float)fading, 0, 1);
    }
}
