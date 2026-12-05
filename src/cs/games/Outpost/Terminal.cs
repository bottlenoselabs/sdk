// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     Diegetic: the screen of the terminal, which is part of the world. The crate in front of the player can hide it, and its button is
///     pressed by pointing the mouse at it, but only within reach: from farther, the player couldn't press it either.
/// </summary>
internal static class Terminal
{
    public const int Panel = 10;
    public const string VentLabel = "VENT COOLANT";

    private static readonly Vector2 Size = new(500, 340);

    // 1.25 by 0.85 meters, on the monitor's 1.3 by 0.9
    private const float UnitsPerMeter = 400;
    private const float Reach = 4;

    public static void Describe(
        GameUI ui,
        Station station,
        Vector3 cameraPosition,
        Matrix4x4 viewProjection,
        ref string? focused)
    {
        var placement = UIPlacement.OnObject(Scene.CreateTerminalScreenTransform(), Vector3.Zero, Quaternion.Identity, UnitsPerMeter, Size, viewProjection);
        ui.Style = Styles.Terminal;
        ui.BeginPanel(Panel, placement, Size);
        ui.Text("REACTOR CONTROL", 32);
        ui.Text($"CORE {station.Temperature:0} K");
        ui.ProgressBar(station.Temperature / Station.MaximumTemperature, new Vector2(444, 20));
        var isOverheating = station.Temperature > 1000;
        ui.Text(isOverheating ? "WARNING: OVERHEATING" : "STATUS: STABLE", 20, isOverheating ? Colors.Red : Colors.Green);
        ui.Space(new Vector2(0, 6));
        var toScreen = Scene.TerminalScreenCenter - cameraPosition;
        var isInReach = new Vector2(toScreen.X, toScreen.Z).Length() <= Reach;
        var buttonSize = new Vector2(444, 64);
        if (isInReach)
        {
            ui.BeginButton(1, buttonSize);
            ui.Text(VentLabel);
            if (ui.EndButton(out var isFocused))
            {
                station.Vent();
            }

            focused = isFocused ? VentLabel : focused;
        }
        else
        {
            ui.BeginBox(buttonSize, Styles.Terminal.Box);
            ui.Text("STEP CLOSER TO USE", 20);
            ui.EndBox();
        }

        ui.EndPanel();
    }
}
