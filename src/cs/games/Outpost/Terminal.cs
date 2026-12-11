// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal static class Terminal
{
    public const int Panel = 10;
    public const string VentLabel = "VENT COOLANT";

    private static readonly Vector2 Size = new(500, 340);

    private const float UnitsPerMeter = 400;
    private const float Reach = 4;

    public static void Describe(
        GameUI ui,
        ref Reactor reactor,
        Matrix4x4 screenTransform,
        Vector3 eyePosition,
        Matrix4x4 viewProjection,
        ref string? focused)
    {
        var placement = UIPlacement.OnObject(screenTransform, Vector3.Zero, Quaternion.Identity, UnitsPerMeter, Size, viewProjection);
        ui.Style = Styles.Terminal;
        ui.BeginPanel(Panel, placement, Size);
        ui.Text(Texts.Terminal.ReactorControl, 32);
        ui.Text(Texts.Terminal.Core((long)MathF.Round(reactor.Temperature, MidpointRounding.AwayFromZero)));
        ui.ProgressBar(reactor.Temperature / Reactor.MaximumTemperature, new Vector2(444, 20));
        ui.Text(reactor.IsOverheating ? Texts.Terminal.Overheating : Texts.Terminal.Stable, 20, reactor.IsOverheating ? Colors.Red : Colors.Green);
        ui.Space(new Vector2(0, 6));
        var toScreen = screenTransform.Translation - eyePosition;
        var isInReach = new Vector2(toScreen.X, toScreen.Z).Length() <= Reach;
        var buttonSize = new Vector2(444, 64);
        if (isInReach)
        {
            ui.BeginButton(1, buttonSize);
            ui.Text(Texts.Terminal.VentCoolant);
            if (ui.EndButton(out var isFocused))
            {
                reactor.Vent();
            }

            focused = isFocused ? VentLabel : focused;
        }
        else
        {
            ui.BeginBox(buttonSize, Styles.Terminal.Box);
            ui.Text(Texts.Terminal.StepCloser, 20);
            ui.EndBox();
        }

        ui.EndPanel();
    }
}
