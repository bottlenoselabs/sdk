// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/misc/01-power of SDL: see README.md
using System.Globalization;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Misc;

/// <summary>
///     Shows whether the computer is plugged in, and how full its battery is.
/// </summary>
internal sealed class Power(Game game) : RendererExample(game)
{
    private static readonly RectangleF Frame = new(100, 200, 440, 80);

    public override void OnDraw()
    {
        var power = Application.GetPowerInfo();
        var (message, background, bar) = power.State switch
        {
            PowerState.OnBattery => ("Running on battery.", Rgba8U.Black, Rgba8U.Red),
            PowerState.NoBattery => ("Plugged in, no battery available.", new Rgba8U(0, 50, 0, 255), Rgba8U.Black),
            PowerState.Charging => ("Charging.", Rgba8U.Black, new Rgba8U(0, 255, 255, 255)),
            PowerState.Charged => ("Charged.", Rgba8U.Black, new Rgba8U(0, 255, 0, 255)),
            _ => ("Power state is unknown.", new Rgba8U(50, 50, 50, 255), Rgba8U.Black)
        };

        Renderer.DrawColor = background;
        Renderer.Clear();
        if (power.Percent is { } percent)
        {
            Renderer.DrawColor = bar;
            Renderer.RenderRectangleFill(Frame with { Width = Frame.Width * percent / 100 });
            Renderer.DrawColor = Rgba8U.White;
            Renderer.RenderRectangle(Frame);

            var timeLeft = power.TimeLeft?.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture) ?? "unknown time";
            DrawCenteredText($"Battery: {percent,3} percent, {timeLeft} remaining", Width / 2, Frame.Y + Frame.Height + 8);
        }

        Renderer.DrawColor = Rgba8U.White;
        DrawCenteredText(message, Width / 2, Frame.Y - 16);
        Renderer.Present();
    }
}
